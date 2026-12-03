using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

namespace CradleLoader.Preloader
{
    /// <summary>
    /// 用 Cecil 在包的程序集里找入口类（<c>CradleLoader.Loader.CLMod</c> 的子类），顺带检查有没有自带 <c>[BepInPlugin]</c>。
    /// 只读元数据，不把包里的 dll 加载进进程。
    /// </summary>
    internal static class ModEntryFinder
    {
        internal const string LoaderAssemblyName = "CradleLoader";
        internal const string ModBaseNamespace = "CradleLoader.Loader";
        internal const string ModBaseName = "CLMod";
        const string ModBaseFullName = ModBaseNamespace + "." + ModBaseName;
        const string BepInPluginFullName = "BepInEx.BepInPlugin";

        /// <summary>
        /// 在 <paramref name="assemblies"/> 里找入口类；没有时返回 null（生成的插件直接继承 CLMod）。
        /// 有 <c>[BepInPlugin]</c>、多于一个入口类、入口类不合规时抛 <see cref="ModPackageException"/>。
        /// <paramref name="isModAssembly"/> 判断某个程序集名是不是模组包的程序集：基类链只在模组包的程序集里往上追，
        /// 走到别处（游戏、BepInEx、系统库）就说明不是 CLMod 的子类，不用去解析那些程序集。
        /// </summary>
        internal static TypeDefinition Find(IEnumerable<AssemblyDefinition> assemblies, Func<string, bool> isModAssembly)
        {
            var candidates = new List<TypeDefinition>();
            foreach (AssemblyDefinition assembly in assemblies)
            {
                foreach (TypeDefinition type in AllTypes(assembly.MainModule))
                {
                    if (type.CustomAttributes.Any(a => a.AttributeType.FullName == BepInPluginFullName))
                    {
                        throw new ModPackageException($"Type '{type.FullName}' has [BepInPlugin]. A mod package must not declare its own BepInEx plugin; derive the entry class from CLMod instead.");
                    }

                    if (type.IsClass && !type.IsValueType && !type.IsInterface && !type.IsAbstract && DerivesFromModBase(type, isModAssembly))
                    {
                        candidates.Add(type);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            if (candidates.Count > 1)
            {
                throw new ModPackageException("More than one entry class derives from CLMod: "
                    + string.Join(", ", candidates.Select(t => t.FullName)) + ". A mod package can have only one.");
            }

            TypeDefinition entry = candidates[0];
            if (!IsVisible(entry))
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must be public.");
            }

            if (entry.IsSealed)
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must not be sealed.");
            }

            if (entry.HasGenericParameters)
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must not be generic.");
            }

            bool hasConstructor = entry.Methods.Any(m => m.IsConstructor && !m.IsStatic && !m.HasParameters
                                                         && (m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly));
            if (!hasConstructor)
            {
                throw new ModPackageException($"Entry class '{entry.FullName}' must have a public or protected parameterless constructor.");
            }

            return entry;
        }

        /// <summary>包括嵌套类型在内的全部类型。</summary>
        static IEnumerable<TypeDefinition> AllTypes(ModuleDefinition module)
        {
            var pending = new Stack<TypeDefinition>(module.Types);
            while (pending.Count > 0)
            {
                TypeDefinition type = pending.Pop();
                yield return type;
                foreach (TypeDefinition nested in type.NestedTypes)
                {
                    pending.Push(nested);
                }
            }
        }

        /// <summary>沿基类链往上找 CradleLoader 的 CLMod；解析不了的基类当作"不是"。</summary>
        static bool DerivesFromModBase(TypeDefinition type, Func<string, bool> isModAssembly)
        {
            TypeReference current = type.BaseType;
            for (int depth = 0; current != null && depth < 64; depth++)
            {
                string scope = ScopeName(current);
                if (current.FullName == ModBaseFullName && scope == LoaderAssemblyName)
                {
                    return true;
                }

                TypeDefinition definition = current as TypeDefinition;
                if (definition == null)
                {
                    if (scope == null || !isModAssembly(scope))
                    {
                        return false;
                    }

                    try
                    {
                        definition = current.Resolve();
                    }
                    catch (AssemblyResolutionException)
                    {
                        return false;
                    }
                }

                current = definition?.BaseType;
            }

            return false;
        }

        /// <summary>类型引用所在的程序集名；同一模块里的类型取模块所属程序集。</summary>
        static string ScopeName(TypeReference type)
        {
            TypeReference element = type.GetElementType();
            return element.Scope switch
            {
                AssemblyNameReference reference => reference.Name,
                ModuleDefinition module => module.Assembly?.Name.Name,
                _ => element.Module?.Assembly?.Name.Name,
            };
        }

        static bool IsVisible(TypeDefinition type)
        {
            for (TypeDefinition current = type; current != null; current = current.DeclaringType)
            {
                if (!(current.IsPublic || current.IsNestedPublic))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// 给 Cecil 用的程序集解析器：只认本次正在装的包（内存里）和已装好的其它包（插件目录里，整块读进内存，不占着文件）。
    /// 找不到时返回 null，Cecil 会把对应的基类当作解析不了。
    /// </summary>
    internal sealed class ModAssemblyResolver : IAssemblyResolver
    {
        readonly Func<string, string> pathOf;
        readonly Dictionary<string, AssemblyDefinition> cache = new(StringComparer.OrdinalIgnoreCase);
        readonly List<AssemblyDefinition> owned = new();

        /// <param name="pathOf">程序集名 → 其它包里对应 dll 的完整路径；不是别的包的程序集时返回 null。</param>
        internal ModAssemblyResolver(Func<string, string> pathOf)
        {
            this.pathOf = pathOf;
        }

        /// <summary>读一个内存里的 dll，登记成可解析；不是托管程序集时抛 <see cref="BadImageFormatException"/>。</summary>
        internal AssemblyDefinition Read(byte[] bytes)
        {
            AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(new System.IO.MemoryStream(bytes), Parameters());
            owned.Add(assembly);
            if (!cache.ContainsKey(assembly.Name.Name))
            {
                cache[assembly.Name.Name] = assembly;
            }

            return assembly;
        }

        public AssemblyDefinition Resolve(AssemblyNameReference name) => Resolve(name, null);

        public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
        {
            if (cache.TryGetValue(name.Name, out AssemblyDefinition cached))
            {
                return cached;
            }

            AssemblyDefinition assembly = null;
            string path = pathOf(name.Name);
            if (path != null && System.IO.File.Exists(path))
            {
                try
                {
                    assembly = AssemblyDefinition.ReadAssembly(new System.IO.MemoryStream(System.IO.File.ReadAllBytes(path)), Parameters());
                    owned.Add(assembly);
                }
                catch (BadImageFormatException)
                {
                    assembly = null;
                }
            }

            cache[name.Name] = assembly;
            return assembly;
        }

        public void Dispose()
        {
            foreach (AssemblyDefinition assembly in owned)
            {
                assembly.Dispose();
            }

            owned.Clear();
            cache.Clear();
        }

        ReaderParameters Parameters() => new() { AssemblyResolver = this, ReadingMode = ReadingMode.Immediate };
    }
}
