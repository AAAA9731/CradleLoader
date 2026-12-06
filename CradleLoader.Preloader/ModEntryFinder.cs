using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Loader.Packages;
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
        /// <paramref name="isGameOrBepInEx"/> 判断某个程序集名是不是游戏、BepInEx 或系统库的程序集：基类链走到那里就说明不是 CLMod 的子类，不用去解析；
        /// 走到别的程序集（本包、别的模组包、普通 BepInEx 插件或库）就用这些程序集所属模块的解析器解析下去，解析不了时记一条警告。
        /// <paramref name="unresolved"/> 为 true 表示有基类解析不了（多半是依赖的模组包还没装），入口类可能没找全；调用方据此不记哈希，下次启动重新找。
        /// </summary>
        internal static TypeDefinition Find(IEnumerable<AssemblyDefinition> assemblies, Func<string, bool> isGameOrBepInEx, string packageId, out bool unresolved)
        {
            unresolved = false;
            var candidates = new List<TypeDefinition>();
            foreach (AssemblyDefinition assembly in assemblies)
            {
                foreach (TypeDefinition type in AllTypes(assembly.MainModule))
                {
                    if (type.CustomAttributes.Any(a => a.AttributeType.FullName == BepInPluginFullName))
                    {
                        throw new ModPackageException($"Type '{type.FullName}' has [BepInPlugin]. A mod package must not declare its own BepInEx plugin; derive the entry class from CLMod instead.");
                    }

                    if (type.IsClass && !type.IsValueType && !type.IsInterface && !type.IsAbstract && DerivesFromModBase(type, isGameOrBepInEx, packageId, ref unresolved))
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

        /// <summary>
        /// 沿基类链往上找 CradleLoader 的 CLMod。CradleLoader 里别的类型、游戏/BepInEx/系统库的类型不可能是 CLMod 的子类，到那里就停；
        /// 基类在别的程序集（普通 BepInEx 插件或库、别的模组包）里时解析过去接着找。解析不了的基类当作"不是"，并记一条警告：
        /// 否则作者只会看到模组"已加载"、入口类却从没运行，查不出原因。解析不了时把 <paramref name="unresolved"/> 置为 true。
        /// </summary>
        static bool DerivesFromModBase(TypeDefinition type, Func<string, bool> isGameOrBepInEx, string packageId, ref bool unresolved)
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
                    if (scope == null || scope == LoaderAssemblyName || isGameOrBepInEx(scope))
                    {
                        return false;
                    }

                    try
                    {
                        definition = current.Resolve();
                    }
                    catch (AssemblyResolutionException)
                    {
                        definition = null;
                    }

                    if (definition == null)
                    {
                        // 基类后面可能还有入口类，记下来让安装方不记哈希、下次重找。
                        unresolved = true;
                        ModPreloader.Logger.LogWarning(
                            $"Mod package '{packageId}': cannot find {current.FullName} (assembly {scope}), the base class of {type.FullName}, so {type.FullName} is not used as the entry class. " +
                            $"If it is meant to be the entry class, put {scope}.dll in the package's Assemblies/ or in BepInEx/plugins, or declare the mod package that provides it as a dependency.");
                        return false;
                    }
                }

                current = definition.BaseType;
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
    /// 给 Cecil 用的程序集解析器，只认两类：本次正在装的包（内存里），以及 <c>pathOf</c> 给出路径的程序集
    /// （已装好的其它包、BepInEx/plugins 和 patchers 里的插件或库、BepInEx/core、游戏的 Managed；整块读进内存，不占着文件，也不加载进进程）。
    /// 找不到时返回 null，Cecil 会把对应的基类当作解析不了。
    /// 不用 BepInEx 的 <c>TypeLoader.CecilResolver</c>：它按路径读、一直占着文件，还会搜到 <c>plugins/CradleLoader.Mods/</c> 里上次装的、即将被替换的旧文件。
    /// </summary>
    internal sealed class ModAssemblyResolver : IAssemblyResolver
    {
        readonly Func<string, string> pathOf;
        readonly Dictionary<string, AssemblyDefinition> cache = new(StringComparer.OrdinalIgnoreCase);
        readonly List<AssemblyDefinition> owned = new();

        /// <param name="pathOf">程序集名 → 对应 dll 的完整路径（别的包或包外已有的程序集）；找不到时返回 null。</param>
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
