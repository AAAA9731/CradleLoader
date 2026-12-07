using HarmonyLib;
using nel;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// Takes over the settings screen's per-frame handling while on the mod settings page: the game would close the whole settings screen on the cancel key here;
    /// instead it first returns to the list on the left, then to the first page; see <see cref="ModSettingsPage.Run"/>.
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.runBoxDesignerEdit))]
    internal static class Patch_UiCFG_runBoxDesignerEdit
    {
        static bool Prefix(UiCFG __instance, ref bool __result)
        {
            if (!ModSettingsPage.Run(__instance))
            {
                return true;
            }

            __result = true;
            return false;
        }
    }
}
