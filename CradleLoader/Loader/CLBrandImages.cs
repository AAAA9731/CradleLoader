using System;
using System.IO;
using CradleLoader.Res;
using XX;

namespace CradleLoader.Loader
{
    /// <summary>Built-in images shipped with CradleLoader; hardcoded under <see cref="Infra.PathsAPI.CLRoot"/> and loaded through its own resource subsystem (<see cref="ResAPI"/>).</summary>
    internal static class CLBrandImages
    {
        /// <summary>File name of the logo (without extension; probing rules same as <c>[CLResource]</c>).</summary>
        const string LogoName = "cl_icon";

        static bool logoResolved;
        static MImage logo;

        /// <summary>CradleLoader's logo; null when the image is missing (purely decorative: no error logged, no magenta placeholder drawn).</summary>
        internal static MImage Logo
        {
            get
            {
                if (!logoResolved)
                {
                    logoResolved = true;
                    logo = Load(LogoName);
                }
                return logo;
            }
        }

        static MImage Load(string name)
        {
            string root = CLAPI.Paths.CLRoot;

            // Check the file exists first: Own.Image logs an error and returns a magenta placeholder texture when the file is missing, which is noise for a decorative image.
            if (!File.Exists(Path.Combine(root, name + ".png")))
            {
                Plugin.Logger.LogInfo(
                    $"[CradleLoader] Bundled image {name}.png was not found in {root}; the UI that uses it is skipped.");
                return null;
            }

            try
            {
                return CLAPI.Res.For("CradleLoader").Mount(root).Own.Image(name);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Failed to load the bundled image {name}.png: {ex.Message}");
                return null;
            }
        }
    }
}
