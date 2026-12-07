using HarmonyLib;
using nel;
using CradleLoader.Settings;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// When a <c>UiCFG</c> is torn down, releases the search filter's references to screen objects, so static fields do not hold destroyed Unity objects (fake null).
    /// Clears only when the torn-down screen is the current state's owner (see <see cref="CLSettingsScreen.Owner"/>); tearing down another screen must not clear state in use.
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.destruct))]
    internal static class Patch_UiCFG_destruct
    {
        static void Postfix(UiCFG __instance)
        {
            if (!CLSettingsScreen.EndScreen(__instance))
            {
                return;
            }

            SettingsSearchFilter.Clear();
            SettingsSearchBox.Forget();
            ModSettingsPage.Forget(__instance);
#if AIC_030_OR_GREATER
            SettingsTabs.Forget(__instance);
#endif
        }
    }
}
