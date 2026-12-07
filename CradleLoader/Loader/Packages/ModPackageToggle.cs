using System;
using System.IO;

namespace CradleLoader.Loader.Packages
{
    /// <summary>Enables or disables mod packages by renaming them in <c>Mods/</c> (adding or removing <c>.disabled</c>). At next launch the preloader installs or removes them by the new name.</summary>
    internal static class ModPackageToggle
    {
        /// <summary>Toggles by renaming; takes effect at next launch. On failure returns false with a reason; does not throw.</summary>
        internal static bool SetEnabled(ModPackage package, bool enabled, out string error)
        {
            if (package.Enabled == enabled)
            {
                error = null;
                return true;
            }

            string from = package.SourcePath;
            string to = enabled ? ModLayout.StripSuffix(from, ModLayout.DisabledSuffix) : from + ModLayout.DisabledSuffix;
            if (File.Exists(to) || Directory.Exists(to))
            {
                error = $"\"{Path.GetFileName(to)}\" already exists.";
                return false;
            }

            try
            {
                if (package.IsFolder)
                {
                    Directory.Move(from, to);
                }
                else
                {
                    File.Move(from, to);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Plugin.Logger.LogWarning($"[CradleLoader] Failed to toggle mod package \"{Path.GetFileName(from)}\": {ex.Message}");
                return false;
            }

            package.SourcePath = to;
            package.Enabled = enabled;
            error = null;
            return true;
        }
    }
}
