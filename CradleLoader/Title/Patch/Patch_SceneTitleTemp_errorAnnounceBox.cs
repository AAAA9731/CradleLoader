using HarmonyLib;
using nel.title;

namespace CradleLoader.Title.Patch
{
    /// <summary>
    /// Hooks <see cref="TitleOverlays"/> (CradleLoader's one-time title notices) into the vanilla "show a notice box before the title menu" gate:
    /// while <c>errorAnnounceBox</c> returns true the top button row does not activate; this patch takes over the return value when vanilla has no notice to show,
    /// so a CradleLoader notice occupies the same slot.
    /// It also blocks, per the setting <see cref="Settings.CLSettings.BlockVanillaErrorPopup"/> (on by default), the vanilla "errors in the last run" notice (only shown with <c>announce 1</c> in <c>_debug.txt</c>):
    /// with mods installed almost every launch writes errors to the vanilla log, so this notice shows every time regardless of whose fault it is; mod errors of this run are listed per mod by <see cref="CLErrorNotice"/>.
    /// Other vanilla notices (save load errors, sound driver errors, etc.) still show.
    /// </summary>
    [HarmonyPatch(typeof(SceneTitleTemp), nameof(SceneTitleTemp.errorAnnounceBox))]
    internal static class Patch_SceneTitleTemp_errorAnnounceBox
    {
        [HarmonyPrefix]
        static void Prefix()
        {
            string path = XX.Logger.error_occur_path;
            if (path == null || !Settings.CLSettings.BlockVanillaErrorPopup)
            {
                return;
            }

            // The vanilla notice checks only this entry (COOK.error_loaded_index is for save load errors and is left alone); once cleared, vanilla treats it as no previous error.
            XX.Logger.error_occur_path = null;
            XX.Logger.loaded_file_error_flag = XX.Logger.ERRORFLAG.NONE;
            Plugin.Logger.LogInfo($"[CradleLoader.Title] Skipped the vanilla \"errors in the previous run\" notice; the vanilla log is kept at {path}");
        }

        [HarmonyPostfix]
        static void Postfix(SceneTitleTemp __instance, bool switch_to_top_state, ref bool __result)
        {
            // Vanilla already has a notice box to show: let it finish; the CradleLoader notice gets its turn on the next pass through this gate.
            if (__result)
            {
                return;
            }

            // Call sites with switch_to_top_state: true switch the state machine back to TOP rather than asking for permission; do not take over.
            if (switch_to_top_state || __instance.state != SceneTitleTemp.STATE.TOP)
            {
                return;
            }

            if (TitleOverlays.Gate(__instance))
            {
                __result = true;
            }
        }
    }
}
