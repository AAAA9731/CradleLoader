using System;
using System.IO;
using System.Linq;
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
    /// <summary>Generates the plugin dll handed to BepInEx for a mod package: About.xml info becomes attributes, and the plugin class inherits the package's entry class.</summary>
    internal static class ModPluginGenerator
    {
        /// <summary>Namespace of the generated plugin classes; only BepInEx sees it, no other code references it.</summary>
        const string PluginNamespace = "CradleLoader.Packages";

        /// <summary>
        /// Generates the plugin dll (<c>cmod.&lt;Id&gt;.dll</c>) in <paramref name="directory"/> and returns its path.
        /// <paramref name="entry"/> is the package's entry class; null when the package has no code or no entry class, in which case the plugin class inherits CLMod directly.
        /// </summary>
        internal static string Generate(ModPackageRecord package, TypeDefinition entry, string directory)
        {
            string assemblyName = ModLayout.PluginAssemblyNameOf(package.Id);
            var name = new AssemblyNameDefinition(assemblyName, new Version(1, 0, 0, 0));
            var parameters = new ModuleParameters
            {
                Kind = ModuleKind.Dll,
                // Writing attributes with enum arguments such as flags makes Cecil resolve the enum type, and the default resolver cannot find BepInEx.Core.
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
        /// CradleLoader's CLMod: referenced by name only, CradleLoader.dll is not read. The version is the preloader's own: both share one version number and are always deployed together.
        /// </summary>
        static TypeReference ModBaseReference(ModuleDefinition module)
        {
            var loader = new AssemblyNameReference(ModEntryFinder.LoaderAssemblyName, typeof(ModPluginGenerator).Assembly.GetName().Version);
            module.AssemblyReferences.Add(loader);
            return new TypeReference(ModEntryFinder.ModBaseNamespace, ModEntryFinder.ModBaseName, module, loader);
        }

        /// <summary>The constructor only calls the base parameterless constructor (the entry class check guarantees one exists; it may be protected).</summary>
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

        /// <summary>Writes [BepInPlugin], then [BepInDependency]: CradleLoader first, then the dependencies in About.xml.</summary>
        static void AddPluginAttributes(ModuleDefinition module, TypeDefinition type, ModPackageRecord package)
        {
            MethodReference pluginCtor = module.ImportReference(
                typeof(BepInPlugin).GetConstructor(new[] { typeof(string), typeof(string), typeof(string) }));
            var plugin = new CustomAttribute(pluginCtor);
            plugin.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, package.Id));
            plugin.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, package.Name));
            plugin.ConstructorArguments.Add(new CustomAttributeArgument(module.TypeSystem.String, package.Version));
            type.CustomAttributes.Add(plugin);

            if (!package.Dependencies.Any(dependency => string.Equals(dependency.Id, ModLayout.LoaderGuid, StringComparison.OrdinalIgnoreCase)))
                type.CustomAttributes.Add(DependencyAttribute(module, ModLayout.LoaderGuid, null));
            foreach (ModDependencyRecord dependency in package.Dependencies)
            {
                type.CustomAttributes.Add(DependencyAttribute(module, dependency.Id, dependency.VersionRange));
            }
        }

        /// <summary>Uses the (guid, range) constructor when there is a version range, otherwise the (guid, flags) constructor with flags = HardDependency.</summary>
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
