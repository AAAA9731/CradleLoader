using HarmonyLib;
using nel;
using CradleLoader.Settings;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// When the settings screen closes, clears the search query and restores filtered rows; on the title screen it also hides the search box window.
    /// Going to the key config page also passes here and clears the search; <see cref="Patch_UiCFG_resume"/> rebuilds it on return.
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.deactivateDesigner))]
    internal static class Patch_UiCFG_deactivateDesigner
    {
        /// <summary>While on the mod settings page, returns to the first page first, so the "last selected" the game records afterwards lands on the first page.</summary>
        static void Prefix(UiCFG __instance) => ModSettingsPage.BeforeDeactivate(__instance);

        static void Postfix(UiCFG __instance)
        {
            SettingsSearchBox.Reset();

            if (__instance.is_title)
            {
                SettingsSearchWindow.Hide();
            }
        }
    }
}
