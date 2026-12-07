using HarmonyLib;
using nel;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>When the current page is the mod settings page, navigation links after a page switch are handled by <see cref="ModSettingsPage.Relink"/>.</summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.MainBoxRelink))]
    internal static class Patch_UiCFG_MainBoxRelink
    {
        static bool Prefix(UiCFG __instance) => !ModSettingsPage.Relink(__instance);
    }
}
