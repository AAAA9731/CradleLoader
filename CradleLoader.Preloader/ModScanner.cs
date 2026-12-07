using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Preloader
{
    /// <summary>Scans the <c>Mods/</c> folder and reads each package's About.xml; reads manifests only, without unpacking.</summary>
    internal static class ModScanner
    {
        /// <summary>
        /// Scans the top level of <c>Mods/</c> and returns the packages to manage (including disabled ones and ones with bad manifests), sorted by file name.
        /// Packages declaring a game version other than <paramref name="gameVersion"/> are treated as absent (not reported or listed); among packages with the same Id only the newest version is kept, the rest are treated as absent with a warning.
        /// Installable packages have <see cref="ModPackageRecord.State"/> = <see cref="ModRecordState.Installed"/> (they may still be failed later).
        /// </summary>
        internal static List<ModPackageRecord> Scan(string gameVersion)
        {
            List<ModPackageRecord> packages = ModFolder.ReadAll(ModLayout.ModsDir);
            packages.RemoveAll(p => ModFolder.IsForOtherGameVersion(p, gameVersion));
            return KeepNewestPerId(packages);
        }

        /// <summary>
        /// Among packages with the same Id (case-insensitive) only the highest version is kept, disabled packages included in the comparison; on equal versions the one whose file name sorts first is kept.
        /// Whether the kept one is enabled or disabled decides the mod's state. The others are removed from the list with a warning.
        /// </summary>
        static List<ModPackageRecord> KeepNewestPerId(List<ModPackageRecord> packages)
        {
            var dropped = new HashSet<ModPackageRecord>();
            foreach (IGrouping<string, ModPackageRecord> group in packages.Where(p => p.Id != null)
                         .GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                ModPackageRecord newest = null;
                SemanticVersioning.Version newestVersion = null;
                foreach (ModPackageRecord package in group)
                {
                    SemanticVersioning.Version.TryParse(package.Version, out SemanticVersioning.Version version);
                    if (newest == null || (version != null && (newestVersion == null || version > newestVersion)))
                    {
                        newest = package;
                        newestVersion = version;
                    }
                }

                foreach (ModPackageRecord package in group.Where(p => p != newest))
                {
                    dropped.Add(package);
                }

                ModPreloader.Logger.LogWarning(
                    $"Several mod packages use the Id '{newest.Id}': {string.Join(", ", group.Select(p => $"{Path.GetFileName(p.SourcePath)} ({p.Version})"))}. " +
                    $"Using the newest, {Path.GetFileName(newest.SourcePath)}; the others are ignored.");
            }

            return dropped.Count == 0 ? packages : packages.Where(p => !dropped.Contains(p)).ToList();
        }
    }
}
