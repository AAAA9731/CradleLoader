using HarmonyLib;
using nel;
using CradleLoader.Settings;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// On the settings screen's "Cancel", rolls back CradleLoader's settings in memory only, without saving (matching the game's step that restores <c>CFG</c> from its snapshot).
    /// Controls are not corrected here; the next <c>resume()</c> syncs them (see <see cref="Patch_UiCFG_resume"/>).
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.revertData))]
    internal static class Patch_UiCFG_revertData
    {
        static void Postfix() => SettingsStore.Revert();
    }
}
