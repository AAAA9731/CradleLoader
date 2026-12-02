using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;

namespace CradleLoader.AI;

internal static class AISettings
{
    static ConfigEntry<bool>? enabled;

    internal static bool Enabled => enabled?.Value ?? true;

    internal static void Resolve()
    {
        try
        {
            string directory = Path.Combine(Paths.ConfigPath, "CradleLoader", "AI");
            Directory.CreateDirectory(directory);
            var file = new ConfigFile(Path.Combine(directory, "CradleLoader.AI.cfg"), true);
            enabled = file.Bind("Runtime", "Enabled", true,
                "Global CradleLoader.AI kill switch. Turning it off immediately restores native AI decisions.");
        }
        catch (Exception ex)
        {
            enabled = null;
            CLAPI.Errors.Report(ex, "Loading CradleLoader.AI settings");
        }
    }
}
