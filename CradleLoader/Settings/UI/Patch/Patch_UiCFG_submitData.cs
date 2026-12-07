using HarmonyLib;
using nel;
using CradleLoader.Settings;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// On the settings screen's "OK", saves CradleLoader's settings to disk, matching <c>CFG.saveSdFile()</c> in the game's <c>submitData</c>.
    /// Values already took effect when the player changed them; this only writes to disk (<see cref="SettingsStore"/> has auto-save turned off).
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.submitData))]
    internal static class Patch_UiCFG_submitData
    {
        static void Postfix() => SettingsStore.Commit();
    }
}
