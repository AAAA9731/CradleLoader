using System;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Bootstrap;
using CradleLoader.Loader.Packages;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MethodAttributes = Mono.Cecil.MethodAttributes;
using TypeAttributes = Mono.Cecil.TypeAttributes;

namespace CradleLoader.Preloader
{
    /// <summary>为模组包生成交给 BepInEx 的插件 dll：About.xml 的信息写成特性，插件类继承包里的入口类。</summary>
    internal static class ModPluginGenerator
    {
        /// <summary>生成的插件类所在的命名空间；只给 BepInEx 看，别的代码不会引用它。</summary>
        const string PluginNamespace = "CradleLoader.Packages";

        /// <summary>
        /// 在 <paramref name="directory"/> 里生成插件 dll（<c>cmod.&lt;Id&gt;.dll</c>），返回文件路径。
        /// <paramref name="entry"/> 是包里的入口类；包里没有代码或没写入口类时为 null，插件类直接继承 CLMod。
        /// </summary>
        internal static string Generate(ModPackageRecord package, TypeDefinition entry, string directory)
        {
            string assemblyName = ModLayout.PluginAssemblyNameOf(package.Id);
            var name = new AssemblyNameDefinition(assemblyName, new Version(1, 0, 0, 0));
            var parameters = new ModuleParameters
            {
                Kind = ModuleKind.Dll,
                // 写 flags 这类枚举参数的特性时 Cecil 要解析枚举类型，默认解析器找不到 BepInEx.Core。
                AssemblyResolver = TypeLoader.CecilResolver,
            };

            string path = Path.Combine(directory, assemblyName + ".dll");
            using (AssemblyDefinition assembly = AssemblyDefinition.CreateAssembly(name, assemblyName, parameters))
            {
                ModuleDefinition module = assembly.MainModule;
                TypeReference baseType = entry != null ? module.ImportReference(entry) : ModBaseReference(module);
                var type = new TypeDefinition(
                    PluginNamespace,
                    "Plugin_" + Regex.Replace(package.Id, "[^A-Za-z0-9]", "_"),
                    TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.BeforeFieldInit,
                    baseType);
                module.Types.Add(type);

                AddConstructor(module, type, baseType);
                AddPluginAttributes(module, type, package);

                assembly.Write(path);
            }

            return path;
        }

        /// <summary>
        /// CradleLoader 的 CLMod：只按名字引用，不读 CradleLoader.dll。
        /// 版本取预加载器自己的版本——两者共用一个版本号、总是成对部署。
        /// </summary>
        static TypeReference ModBaseReference(ModuleDefinition module)
        {
            var loader = new AssemblyNameReference(ModEntryFinder.LoaderAssemblyName, typeof(ModPluginGenerator).Assembly.GetName().Version);
            module.AssemblyReferences.Add(loader);
            return new TypeReference(ModEntryFinder.ModBaseNamespace, ModEntryFinder.ModBaseName, module, loader);
        }

        /// <summary>构造函数只调基类的无参构造函数（入口类检查过一定有，可能是 protected）。</summary>
        static void AddConstructor(ModuleDefinition module, TypeDefinition type, TypeReference baseType)
        {
            var baseCtor = new MethodReference(".ctor", module.TypeSystem.Void, baseType) { HasThis = true };

            var ctor = new MethodDefinition(
                ".ctor",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName,
                module.TypeSystem.Void);
            ILProcessor il = ctor.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, baseCtor);
            il.Emit(OpCodes.Ret);
            type.Methods.Add(ctor);
        }

        /// <summary>写 [BepInPlugin]，然后是 [BepInDependency]：先依赖 CradleLoader，再是 About.xml 里的依赖。</summary>
        static void AddPluginAttributes(ModuleDefinition module, TypeDefinition type, ModPackageRecord package)
        {
            MethodReference pluginCtor = module.ImportReference(
                typeof(BepInPlugin).GetConstructor(new[] { typeof(string), typeof(string), typeof(string) }));
            var plugin = new CustomAttribute(pluginCtor);
            plugin.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, package.Id));
            plugin.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, package.Name));
            plugin.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, package.Version));
            type.CustomAttributes.Add(plugin);

            type.CustomAttributes.Add(DependencyAttribute(module, ModLayout.LoaderGuid, null));
            foreach (ModDependencyRecord dependency in package.Dependencies)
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
