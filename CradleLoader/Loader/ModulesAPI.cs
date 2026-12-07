using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.Mono.Bootstrap;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Loader
{
    /// <summary>Read-only view of the plugins BepInEx has loaded, from <see cref="CLAPI.Modules"/>; handles the null check for <c>UnityChainloader.Instance</c> possibly not being ready in one place.</summary>
    public sealed class ModulesAPI
    {
        internal ModulesAPI() { }

        /// <summary>Whether a BepInEx plugin is loaded, for soft dependency checks; pass the plugin GUID, not the assembly name.</summary>
        public bool IsLoaded(string pluginGuid)
            => !string.IsNullOrEmpty(pluginGuid)
               && UnityChainloader.Instance?.Plugins.ContainsKey(pluginGuid) == true;

        /// <summary>All plugins BepInEx has loaded. An empty collection while the Chainloader is not ready.</summary>
        public IEnumerable<PluginInfo> Plugins
            => UnityChainloader.Instance?.Plugins.Values ?? Enumerable.Empty<PluginInfo>();

        /// <summary>
        /// Assemblies of loaded plugins plus all assemblies in loaded mod packages' <c>Assemblies/</c> (deduplicated, including CradleLoader itself);
        /// the default scope of the various scanners; see <see cref="CradleLoader.Infra.TypesAPI.InPlugins"/>.
        /// </summary>
        public IEnumerable<Assembly> PluginAssemblies
            => Plugins.Select(p => p.Instance?.GetType().Assembly)
                      .Concat(ModPackageRegistry.Loaded.SelectMany(p => p.Assemblies))
                      .Where(a => a != null)
                      .Distinct();

        /// <summary>
        /// Mod packages found in <c>Mods/</c> in this launch, including disabled ones and ones that failed to load (packages that do not support the current game version, and older versions of the same Id, are left out).
        /// The preloader scans before BepInEx loads plugins, so this is available from CradleLoader's Awake on; each package's <see cref="ModPackage.State"/> is final only after BepInEx has loaded all plugins.
        /// </summary>
        public IReadOnlyList<ModPackage> Packages => ModPackageRegistry.All;

        /// <summary>
        /// Id of the mod: for mod packages the Id in Main.cminfo (the About.xml Id once packaged), for plain plugins the plugin GUID; <c>null</c> when the assembly belongs to no loaded plugin.
        /// Use this to build keys stored in saves or game data, not <see cref="ModNameOf"/>: names are for players and may be localized or change.
        /// </summary>
        internal static string ModIdOf(Assembly assembly)
        {
            string id = ModPackageRegistry.Of(assembly)?.Id;
            if (!string.IsNullOrEmpty(id))
            {
                return id;
            }

            foreach (PluginInfo plugin in CLAPI.Modules.Plugins)
            {
                if (plugin.Instance != null && plugin.Instance.GetType().Assembly == assembly)
                {
                    return string.IsNullOrEmpty(plugin.Metadata?.GUID) ? null : plugin.Metadata.GUID;
                }
            }

            return null;
        }

        /// <summary>Mod name shown to players: the package name for mod packages, the plugin name for plain plugins; <c>null</c> when the assembly belongs to no loaded plugin.</summary>
        internal static string ModNameOf(Assembly assembly)
        {
            string name = ModPackageRegistry.Of(assembly)?.Name;
            if (!string.IsNullOrEmpty(name))
            {
                return name;
            }

            foreach (PluginInfo plugin in CLAPI.Modules.Plugins)
            {
                if (plugin.Instance != null && plugin.Instance.GetType().Assembly == assembly)
                {
                    return string.IsNullOrEmpty(plugin.Metadata?.Name) ? null : plugin.Metadata.Name;
                }
            }

            return null;
        }
    }
}
