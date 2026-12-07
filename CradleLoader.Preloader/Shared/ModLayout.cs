using System;
using System.IO;
using BepInEx;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// Folder conventions for mod packages. Shared source file between the preloader and CradleLoader (compiled once on each side),
    /// depending only on BepInEx's <see cref="Paths"/>, which is already set up during preload.
    /// </summary>
    internal static class ModLayout
    {
        /// <summary>BepInEx plugin GUID of CradleLoader itself; every plugin generated for a mod package hard-depends on it.</summary>
        internal const string LoaderGuid = "CradleLoader";

        internal const string CmodSuffix = ".cmod";
        internal const string DisabledSuffix = ".disabled";
        internal const string DllSuffix = ".dll";

        /// <summary>The resources folder <c>Res/</c> in a package, installed to <c>content/Res/&lt;Id&gt;/</c>.</summary>
        internal const string ResFolder = "Res";

        /// <summary>Mod package folder: <c>game folder/Mods/</c>.</summary>
        internal static string ModsDir => Path.Combine(Paths.GameRootPath, "Mods");

        /// <summary>CradleLoader's runtime output and state folder: <c>BepInEx/CradleLoader/</c>.</summary>
        internal static string StateDir => Path.Combine(Paths.BepInExRootPath, "CradleLoader");

        /// <summary>State file written by the preloader and read by CradleLoader: <c>BepInEx/CradleLoader/mods-state.xml</c>.</summary>
        internal static string StateFile => Path.Combine(StateDir, "mods-state.xml");

        /// <summary>Mod content root for each module: <c>BepInEx/CradleLoader/content/</c>, containing <c>&lt;module&gt;/&lt;mod Id&gt;/</c>.</summary>
        internal static string ContentDir => Path.Combine(StateDir, "content");

        /// <summary>Root of BepInEx plugins generated for mod packages: <c>BepInEx/plugins/CradleLoader.Mods/</c>, one subfolder named by Id per package.</summary>
        internal static string ModPluginsDir => Path.Combine(Paths.PluginPath, "CradleLoader.Mods");

        /// <summary>BepInEx plugins folder <c>BepInEx/plugins/</c>: every "BepInEx plugin" the mod manager lists is under it (except CradleLoader itself and <see cref="ModPluginsDir"/>).</summary>
        internal static string PluginsDir => Paths.PluginPath;

        /// <summary>Plugin enable/disable requests: written by CradleLoader, applied and deleted by the preloader on next launch; see <see cref="PluginToggleFile"/>.</summary>
        internal static string PluginTogglesFile => Path.Combine(StateDir, "plugin-toggles.xml");

        /// <summary>Temp folder for in-game zip install: <c>BepInEx/CradleLoader/install-tmp/</c>; deleted when the install finishes or is cancelled.</summary>
        internal static string InstallTempDir => Path.Combine(StateDir, "install-tmp");

        /// <summary>A package's plugin folder: the package's dlls and the generated plugin dll.</summary>
        internal static string PluginDirectoryOf(string id) => Path.Combine(ModPluginsDir, id);

        /// <summary>A package's content folder for a module: <c>content/&lt;module&gt;/&lt;Id&gt;/</c>.</summary>
        internal static string ContentDirectoryOf(string module, string id) => Path.Combine(ContentDir, module, id);

        /// <summary>Assembly name of the generated plugin (also its file name without extension).</summary>
        internal static string PluginAssemblyNameOf(string id) => "cmod." + id;

        /// <summary>
        /// Whether <paramref name="path"/> is under <paramref name="directory"/> (excluding the folder itself), case-insensitive (Windows file system). Returns false for invalid paths.
        /// </summary>
        internal static bool IsUnder(string path, string directory)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(directory))
            {
                return false;
            }

            try
            {
                string root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Path relative to the BepInEx root (<c>/</c>-separated), used for output in the state file; returns the full path unchanged when it is not under the BepInEx folder.</summary>
        internal static string ToStatePath(string path)
        {
            string full = Path.GetFullPath(path);
            return IsUnder(full, Paths.BepInExRootPath)
                ? full.Substring(Path.GetFullPath(Paths.BepInExRootPath).TrimEnd(Path.DirectorySeparatorChar).Length + 1).Replace(Path.DirectorySeparatorChar, '/')
                : full;
        }

        /// <summary>Inverse of <see cref="ToStatePath"/>.</summary>
        internal static string FromStatePath(string path)
            => Path.IsPathRooted(path) ? path : Path.Combine(Paths.BepInExRootPath, path.Replace('/', Path.DirectorySeparatorChar));

        /// <summary>Strips trailing <c>.disabled</c> and <c>.cmod</c> from a file name, used as the display name when the manifest cannot be read.</summary>
        internal static string DisplayNameOf(string fileName) => StripSuffix(StripSuffix(fileName, DisabledSuffix), CmodSuffix);

        internal static string StripSuffix(string text, string suffix)
            => text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? text.Substring(0, text.Length - suffix.Length) : text;
    }
}
