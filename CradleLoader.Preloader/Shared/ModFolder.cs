using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// Lists the packages at the top level of <c>Mods/</c> and reads each About.xml, without unpacking or filtering. The preloader's <c>ModScanner</c> filters by game version and Id on top of this,
    /// and in-game zip install uses it to find older packages with the same Id. Shared source file between the preloader and CradleLoader.
    /// </summary>
    internal static class ModFolder
    {
        /// <summary>
        /// All packages at the top level of <paramref name="modsDir"/> (including disabled ones and ones with bad manifests), sorted by file name; an empty list when the folder does not exist.
        /// A package is: a folder not starting with <c>.</c> (may have a <c>.disabled</c> suffix), <c>*.cmod</c>, or <c>*.cmod.disabled</c>.
        /// </summary>
        internal static List<ModPackageRecord> ReadAll(string modsDir)
        {
            var packages = new List<ModPackageRecord>();
            if (!Directory.Exists(modsDir))
            {
                return packages;
            }

            foreach (string path in Directory.GetFileSystemEntries(modsDir))
            {
                bool isFolder = Directory.Exists(path);
                if (IsPackage(Path.GetFileName(path), isFolder))
                {
                    packages.Add(ReadPackage(path, isFolder));
                }
            }

            return packages.OrderBy(p => Path.GetFileName(p.SourcePath), StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Whether this entry at the top level of <c>Mods/</c> is a package.</summary>
        internal static bool IsPackage(string fileName, bool isFolder)
        {
            return isFolder
                ? !fileName.StartsWith(".", StringComparison.Ordinal)
                : fileName.EndsWith(ModLayout.CmodSuffix, StringComparison.OrdinalIgnoreCase)
                  || fileName.EndsWith(ModLayout.CmodSuffix + ModLayout.DisabledSuffix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The manifest was read but declares a game version other than <paramref name="gameVersion"/>: a package for another game version. Packages without GameVersion count for every version.</summary>
        internal static bool IsForOtherGameVersion(ModPackageRecord package, string gameVersion)
            => package.Id != null && package.GameVersion != null && gameVersion != null
               && !string.Equals(package.GameVersion, gameVersion, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Reads one package's manifest: disabled packages are Disabled (a manifest error is still recorded and shown in the mod manager, but does not count as a load failure),
        /// enabled packages whose manifest is unreadable or invalid are Invalid, the rest are Installed (game version and Id are filtered later).
        /// </summary>
        static ModPackageRecord ReadPackage(string path, bool isFolder)
        {
            string fileName = Path.GetFileName(path);
            var package = new ModPackageRecord
            {
                SourcePath = path,
                IsFolder = isFolder,
                Enabled = !fileName.EndsWith(ModLayout.DisabledSuffix, StringComparison.OrdinalIgnoreCase),
                Name = ModLayout.DisplayNameOf(fileName),
            };

            try
            {
                ModManifest.Load(package);
                package.State = package.Enabled ? ModRecordState.Installed : ModRecordState.Disabled;
            }
            catch (Exception ex)
            {
                // Affects only this package; the ModPackageException message is meant for the player. A package that is not a valid zip counts as an "unpack error".
                // Packages the player disabled do not count as failures; otherwise the title screen would show the load failure notice on every launch.
                ModProblemKind kind = ex.InnerException is InvalidDataException ? ModProblemKind.Install : ModProblemKind.Manifest;
                package.Fail(package.Enabled ? ModRecordState.Invalid : ModRecordState.Disabled, kind,
                    ex is ModPackageException ? ex.Message : "About/About.xml: " + ex.Message);
            }

            return package;
        }
    }
}
