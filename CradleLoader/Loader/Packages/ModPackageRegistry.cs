using System;
using System.Collections.Generic;
using System.Reflection;

namespace CradleLoader.Loader.Packages
{
    /// <summary>All mod packages of this launch (from the state file written by the preloader), plus lookup of the owning package by Id, assembly or file path. Read and written only on the main thread.</summary>
    internal static class ModPackageRegistry
    {
        static List<ModPackage> all = [];
        static readonly Dictionary<string, ModPackage> byId = new(StringComparer.Ordinal);
        static readonly Dictionary<Assembly, ModPackage> byAssembly = [];
        static readonly List<ModPackage> loaded = [];

        /// <summary>All packages of this launch, including disabled and broken ones; available once CradleLoader's Awake has read the state file.</summary>
        internal static IReadOnlyList<ModPackage> All => all;

        /// <summary>Loaded packages, in BepInEx load order.</summary>
        internal static IReadOnlyList<ModPackage> Loaded => loaded;

        /// <summary>Registers all packages; on duplicate Ids only the first is kept (the preloader already keeps only one per Id).</summary>
        internal static void SetAll(List<ModPackage> packages)
        {
            all = packages ?? [];
            byId.Clear();
            foreach (ModPackage package in all)
            {
                if (package.Id != null && !byId.ContainsKey(package.Id))
                {
                    byId[package.Id] = package;
                }
            }
        }

        /// <summary>Records a successfully loaded package; <see cref="ModPackage.Assemblies"/> must be filled first; call once per package in load order.</summary>
        internal static void MarkLoaded(ModPackage package)
        {
            loaded.Add(package);
            foreach (Assembly assembly in package.Assemblies)
            {
                byAssembly[assembly] = package;
            }
        }

        internal static ModPackage Find(string id)
            => id != null && byId.TryGetValue(id, out ModPackage package) ? package : null;

        /// <summary>Package an assembly belongs to: an assembly from the package's Assemblies/, or the plugin assembly generated for the package (both in the package's plugin folder); null otherwise. Works already in the package's own Awake.</summary>
        internal static ModPackage Of(Assembly assembly)
        {
            if (assembly == null)
            {
                return null;
            }
            if (byAssembly.TryGetValue(assembly, out ModPackage package))
            {
                return package;
            }
            string location;
            try
            {
                location = assembly.Location;
            }
            catch
            {
                // Dynamic assemblies have no location; reading Location throws.
                return null;
            }
            return OfLocation(location);
        }

        /// <summary>Which package's plugin folder a path falls in; null when in none.</summary>
        internal static ModPackage OfLocation(string path)
        {
            foreach (ModPackage package in all)
            {
                if (ModLayout.IsUnder(path, package.PluginDirectory))
                {
                    return package;
                }
            }
            return null;
        }
    }
}
