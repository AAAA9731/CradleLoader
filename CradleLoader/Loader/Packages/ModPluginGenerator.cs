using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Bootstrap;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MethodAttributes = Mono.Cecil.MethodAttributes;
using TypeAttributes = Mono.Cecil.TypeAttributes;

namespace CradleLoader.Loader.Packages
{
    /// <summary>为模组包生成最终交给 BepInEx 的插件 dll：About.xml 的信息写成特性，插件类继承包里的入口类。</summary>
    internal static class ModPluginGenerator
    {
        /// <summary>生成的插件类所在的命名空间；只给 BepInEx 看，别的代码不会引用它。</summary>
        const string PluginNamespace = "CradleLoader.Packages";

        /// <summary>
        /// 生成插件 dll，放在 <c>&lt;RootDirectory&gt;/Plugin/</c>（目录里只有这一个文件），返回这个目录。
        /// <paramref name="baseType"/> 是包里的入口类，包里没有代码或没写入口类时是 <see cref="CLMod"/>。
        /// </summary>
        internal static string Generate(ModPackage package, Type baseType)
        {
            string dir = Path.Combine(package.RootDirectory, "Plugin");
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
            Directory.CreateDirectory(dir);

            string assemblyName = "cmod." + package.Id;
            var name = new AssemblyNameDefinition(assemblyName, new Version(1, 0, 0, 0));
            var parameters = new ModuleParameters
            {
                Kind = ModuleKind.Dll,
                // 写 flags 这类枚举参数的特性时 Cecil 要解析枚举类型，默认解析器找不到 BepInEx.Core。
                AssemblyResolver = TypeLoader.CecilResolver,
            };

            using (AssemblyDefinition assembly = AssemblyDefinition.CreateAssembly(name, assemblyName, parameters))
            {
                ModuleDefinition module = assembly.MainModule;
                var type = new TypeDefinition(
                    PluginNamespace,
                    "Plugin_" + Regex.Replace(package.Id, "[^A-Za-z0-9]", "_"),
                    TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.BeforeFieldInit,
                    module.ImportReference(baseType));
                module.Types.Add(type);

                AddConstructor(module, type, baseType);
                AddPluginAttributes(module, type, package);

                assembly.Write(Path.Combine(dir, assemblyName + ".dll"));
            }

            return dir;
        }

        /// <summary>构造函数只调基类的无参构造函数。基类构造函数可能是 protected，所以非公开的也要取。</summary>
        static void AddConstructor(ModuleDefinition module, TypeDefinition type, Type baseType)
        {
            ConstructorInfo baseCtor = baseType.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);

            var ctor = new MethodDefinition(
                ".ctor",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName,
                module.TypeSystem.Void);
            ILProcessor il = ctor.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, module.ImportReference(baseCtor));
            il.Emit(OpCodes.Ret);
            type.Methods.Add(ctor);
        }

        /// <summary>写 [BepInPlugin]，然后是 [BepInDependency]：先依赖 CradleLoader，再是 About.xml 里的依赖。</summary>
        static void AddPluginAttributes(ModuleDefinition module, TypeDefinition type, ModPackage package)
        {
            MethodReference pluginCtor = module.ImportReference(
                typeof(BepInPlugin).GetConstructor(new[] { typeof(string), typeof(string), typeof(string) }));
            var plugin = new CustomAttribute(pluginCtor);
            plugin.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, package.Id));
            plugin.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, package.Name));
            plugin.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, package.Version));
            type.CustomAttributes.Add(plugin);

            type.CustomAttributes.Add(DependencyAttribute(module, MyPluginInfo.PLUGIN_GUID, null));
            foreach (ModDependency dependency in package.Dependencies)
            {
                type.CustomAttributes.Add(DependencyAttribute(module, dependency.Id, dependency.VersionRange));
            }
        }

        /// <summary>有版本范围用 (guid, range) 版构造函数，没有就用 (guid, flags) 版，flags 为 HardDependency。</summary>
        static CustomAttribute DependencyAttribute(ModuleDefinition module, string guid, string versionRange)
        {
            if (versionRange != null)
            {
                var ranged = new CustomAttribute(module.ImportReference(
                    typeof(BepInDependency).GetConstructor(new[] { typeof(string), typeof(string) })));
                ranged.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, guid));
                ranged.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, versionRange));
                return ranged;
            }

            var hard = new CustomAttribute(module.ImportReference(
                typeof(BepInDependency).GetConstructor(new[] { typeof(string), typeof(BepInDependency.DependencyFlags) })));
            hard.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, guid));
            hard.ConstructorArguments.Add(new CustomAttributeArgument(
                module.ImportReference(typeof(BepInDependency.DependencyFlags)),
                (int)BepInDependency.DependencyFlags.HardDependency));
            return hard;
        }
    }
}
