using HarmonyLib;
using nel.gm;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// The ESC menu's settings category caches its <c>UiCFG</c> instance and reuses it on the next open. If another settings screen was created meanwhile
    /// (clicking "Settings" in the FATAL scene), CradleLoader's screen state now belongs to that screen, and the mod settings page and search records on the reused old instance no longer match.
    /// This checks before opening: if the state does not belong to this instance, the game is made to release the cached screen entirely, and it then creates a new one as usual, rebuilding the state.
    /// </summary>
    [HarmonyPatch(typeof(UiGMCCfg), nameof(UiGMCCfg.initAppearMain))]
    internal static class Patch_UiGMCCfg_initAppearMain
    {
        static void Prefix(UiGMCCfg __instance)
        {
            if (__instance.EditCfg != null && !ReferenceEquals(CLSettingsScreen.Owner, __instance.EditCfg))
            {
                __instance.releaseEvac();
            }
        }
    }
}
