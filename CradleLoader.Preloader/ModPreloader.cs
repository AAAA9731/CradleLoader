using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Preloader.Core.Patching;

namespace CradleLoader.Preloader
{
    /// <summary>
    /// Entry point of the BepInEx preloader patcher. Patches no assemblies; it only borrows the timing of <see cref="BasePatcher.Initialize"/> (before BepInEx scans the plugins folder) to sort out mod packages, see <see cref="ModInstaller"/>.
    /// BepInEx then loads the plugins generated for mod packages like any ordinary plugin.
    /// </summary>
    [PatcherPluginInfo(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public sealed class ModPreloader : BasePatcher
    {
        const string MetadataKey = "AicGameVersion";

        internal static ManualLogSource Logger { get; private set; }

        public override void Initialize()
        {
            Logger = Log;
            try
            {
                ModInstaller.Run(BuiltFor(), RunningGameVersion());
            }
            catch (Exception ex)
            {
                // If sorting fails, plugins still holds last time's output and BepInEx loads it as usual; CradleLoader shows a notice when it finds the state file was not written this launch.
                Log.LogError($"Mod packages could not be prepared: {ex}");
            }
        }

        /// <summary>Game version targeted at compile time (AicGameVersion assembly metadata), e.g. <c>0.30i</c>; null when unreadable.</summary>
        static string BuiltFor()
        {
            foreach (AssemblyMetadataAttribute attribute in typeof(ModPreloader).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (attribute.Key == MetadataKey)
                {
                    return string.IsNullOrEmpty(attribute.Value) ? null : attribute.Value;
                }
            }

            return null;
        }

        /// <summary>
        /// The running game version: Unity cannot be queried yet during preload, so, like the build script, this finds the first version number in <c>globalgamemanagers</c>. Null when unreadable.
        /// </summary>
        static string RunningGameVersion()
        {
            try
            {
                string file = Path.Combine(Paths.GameDataPath, "globalgamemanagers");
                if (!File.Exists(file))
                {
                    return null;
                }

                // Converts the binary file to characters one byte at a time (like Latin-1), independent of which encodings the runtime has.
                byte[] bytes = File.ReadAllBytes(file);
                var chars = new char[bytes.Length];
                for (int i = 0; i < bytes.Length; i++)
                {
                    chars[i] = (char)bytes[i];
                }

                Match match = Regex.Match(new string(chars), @"0\.\d{2}[a-z]?\d*");
                return match.Success ? match.Value : null;
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"Could not read the game version: {ex.Message}");
                return null;
            }
        }
    }
}
