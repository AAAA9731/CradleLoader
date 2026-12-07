using HarmonyLib;
using nel;
using CradleLoader.Settings;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// On reopening the settings screen, pushes the settings' current values back to the controls and retakes the rollback snapshot.
    /// The ESC menu's settings category (<c>UiGMCCfg</c>) creates a <c>UiCFG</c> only on first open and reuses it through <c>resume()</c> afterwards, so the screen may still show stale values.
    /// The title screen creates a new one each time; only returning from the key config page goes through <c>resume()</c>. That is mid-edit, so the snapshot is not retaken, otherwise "Cancel" could not roll back to the values on entry.
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.resume))]
    internal static class Patch_UiCFG_resume
    {
        /// <summary>Safety net: if closing failed to leave the mod settings page, return to the first page before reopening.</summary>
        static void Prefix(UiCFG __instance, out bool __state)
        {
            // The game's resume() changes the state to INITTED, so record here first whether this is a return from the key config page.
            __state = __instance.ui_state == UiCFG.STATE.KEYCON;
            ModSettingsPage.Close(__instance);
        }

        static void Postfix(UiCFG __instance, bool __state)
        {
            CLSettingsScreen.Sync(__instance);
            if (!__state)
            {
                SettingsStore.Snapshot();
            }

            // Returning from the key config page on the title screen shows the search box again; the ESC menu's search box hides and shows with the menu, nothing to do.
            if (__instance.is_title)
            {
                SettingsSearchWindow.Resume();
            }
        }
    }
}
