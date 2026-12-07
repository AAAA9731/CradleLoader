using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Unity.Mono.Bootstrap;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// Plain BepInEx plugin DLLs of this launch (<see cref="ModsState.Plugins"/> written to the state file by the preloader's scan), plus enable/disable requests made by the player in the mod manager.
    /// Plugin DLLs are already loaded while the game runs and cannot be renamed, so toggles are written to <see cref="PluginToggleFile"/> and carried out by the preloader at next launch.
    /// </summary>
    internal static class PluginFileRegistry
    {
        static List<PluginFile> all = new();

        /// <summary>Plugin DLLs, sorted by relative path. Empty when there is no state file.</summary>
        internal static IReadOnlyList<PluginFile> All => all;

        /// <summary>
        /// Called by <see cref="ModPackageLoader.Install"/>: builds the list from the state file, and also reads requests not yet carried out (left behind when the preloader did not run this time), which the page still shows as "enabled/disabled after restart".
        /// </summary>
        internal static void Load(ModsState state)
        {
            all = state?.Plugins.Where(p => !string.IsNullOrEmpty(p.RelativePath)).Select(p => new PluginFile(p)).ToList() ?? new List<PluginFile>();

            Dictionary<string, bool> requests;
            try
            {
                requests = PluginToggleFile.Read(ModLayout.PluginTogglesFile);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Could not read {ModLayout.PluginTogglesFile}: {ex.Message}");
                return;
            }

            foreach (PluginFile file in all)
            {
                if (requests.TryGetValue(file.RelativePath, out bool enabled) && enabled != file.EnabledAtLaunch)
                {
                    file.Requested = enabled;
                }
            }
        }

        /// <summary>
        /// Merges <paramref name="changes"/> (plugin DLL → whether to enable) into existing requests and writes them all to the request file; on success each entry's <see cref="PluginFile.Requested"/> is updated.
        /// Entries switched back to this launch's state are removed from the requests. Returns false when writing fails, with the reason in <paramref name="error"/>; entries stay as they were.
        /// </summary>
        internal static bool Request(IReadOnlyDictionary<PluginFile, bool> changes, out string error)
        {
            var next = new Dictionary<PluginFile, bool?>();
            var requests = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (PluginFile file in all)
            {
                bool target = changes.TryGetValue(file, out bool changed) ? changed : file.EnabledNext;
                next[file] = target == file.EnabledAtLaunch ? null : target;
                if (target != file.EnabledAtLaunch)
                {
                    requests[file.RelativePath] = target;
                }
            }

            try
            {
                PluginToggleFile.Write(ModLayout.PluginTogglesFile, requests);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }

            foreach (KeyValuePair<PluginFile, bool?> item in next)
            {
                item.Key.Requested = item.Value;
            }

            error = null;
            return true;
        }

        /// <summary>
        /// Whether this row's DLL has been loaded by BepInEx this run (only accurate when asked after BepInEx finishes loading). The GUID alone is not enough: of an old and a new DLL with the same GUID only one loads,
        /// and both rows saying "loaded" would mislead, so the load source must also be this row's DLL.
        /// </summary>
        internal static bool IsLoaded(string guid, string relativePath)
        {
            return guid != null
                   && UnityChainloader.Instance?.Plugins is { } plugins
                   && plugins.TryGetValue(guid, out PluginInfo info)
                   && info.Instance != null
                   && IsFrom(info, relativePath);
        }

        /// <summary>Whether the plugin was loaded from the DLL at <paramref name="relativePath"/> (case-insensitive path). An empty <c>Location</c> or failed path resolution counts as no.</summary>
        static bool IsFrom(PluginInfo info, string relativePath)
        {
            if (string.IsNullOrEmpty(info.Location))
            {
                return false;
            }

            try
            {
                string expected = Path.GetFullPath(Path.Combine(BepInEx.Paths.PluginPath, relativePath.Replace('/', Path.DirectorySeparatorChar)));
                return string.Equals(Path.GetFullPath(info.Location), expected, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Plugins in other plugin DLLs and mod packages (About.xml dependencies are BepInEx dependencies) that hard-depend on any plugin in <paramref name="file"/>, display names deduplicated.
        /// Only those still enabled at next launch, for the hint "they will not load either after disabling".
        /// </summary>
        internal static List<string> DependentsOf(PluginFile file)
        {
            var guids = new HashSet<string>(file.Plugins.Select(p => p.Guid).Where(g => g != null), StringComparer.OrdinalIgnoreCase);
            var names = new List<string>();
            foreach (PluginFile other in all)
            {
                if (other == file || !other.EnabledNext)
                {
                    continue;
                }

                foreach (PluginRecord plugin in other.Plugins)
                {
                    if (plugin.Dependencies.Any(d => !d.Soft && d.Guid != null && guids.Contains(d.Guid)))
                    {
                        names.Add(plugin.Name ?? plugin.Guid ?? other.FileName);
                    }
                }
            }

            foreach (ModPackage package in ModPackageRegistry.All)
            {
                if (package.Enabled && package.Dependencies.Any(d => d.Id != null && guids.Contains(d.Id)))
                {
                    names.Add(package.Name ?? package.Id);
                }
            }

            return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    /// <summary>A BepInEx plugin DLL in the mod manager: the whole DLL is enabled or disabled together.</summary>
    internal sealed class PluginFile
    {
        internal PluginFile(PluginFileRecord record)
        {
            RelativePath = record.RelativePath;
            EnabledAtLaunch = record.Enabled;
            Plugins = record.Plugins.ToList();
            Problem = record.Problem;
        }

        /// <summary>Path relative to <c>BepInEx/plugins/</c> (<c>/</c>-separated), recorded by the enabled file name (without <c>.disabled</c>).</summary>
        internal string RelativePath { get; }

        /// <summary>File name (without folder and <c>.disabled</c>).</summary>
        internal string FileName => RelativePath.Substring(RelativePath.LastIndexOf('/') + 1);

        /// <summary>Whether it was enabled at this launch (whether the file is <c>.dll</c> or <c>.dll.disabled</c>).</summary>
        internal bool EnabledAtLaunch { get; }

        /// <summary>State to switch to at next launch, already written to the request file; null when there is no request.</summary>
        internal bool? Requested { get; set; }

        /// <summary>State after next launch: per the request if any, otherwise the same as this launch.</summary>
        internal bool EnabledNext => Requested ?? EnabledAtLaunch;

        /// <summary>Plugins in the DLL (<c>[BepInPlugin]</c>).</summary>
        internal IReadOnlyList<PluginRecord> Plugins { get; }

        /// <summary>Reason the preloader could not read the DLL or failed to carry out a toggle request (full English sentence); null if none.</summary>
        internal string Problem { get; }

        /// <summary>Display name: the plugins' Names joined with " / "; the file name when there are none.</summary>
        internal string DisplayName
        {
            get
            {
                List<string> names = Plugins.Select(p => p.Name ?? p.Guid).Where(n => !string.IsNullOrEmpty(n)).ToList();
                return names.Count == 0 ? FileName : string.Join(" / ", names);
            }
        }
    }
}
