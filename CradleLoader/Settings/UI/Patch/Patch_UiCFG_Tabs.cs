#if AIC_030_OR_GREATER
using System;
using HarmonyLib;
using nel;
using XX;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>After each category page's content is built: records the game's entries and in-page buttons for search; see <see cref="SettingsTabs.OnTabContentCreated"/>.</summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.createBoxDesignerContentMain))]
    internal static class Patch_UiCFG_createBoxDesignerContentMain
    {
        static void Postfix(UiCFG __instance, Designer CurTab, UiCFG.CATEG categ)
        {
            try
            {
                SettingsTabs.OnTabContentCreated(__instance, CurTab, categ);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, $"registering settings tab {categ} for search");
            }
        }
    }

    /// <summary>Left/right keys / LT RT switching settings categories skip tabs disabled by search; only applies to the current settings screen's tab row.</summary>
    [HarmonyPatch(typeof(ColumnRow), "fnSlided")]
    internal static class Patch_ColumnRow_fnSlided
    {
        static bool Prefix(ColumnRow __instance, ref int move, ref bool __result)
        {
            if (SettingsTabs.AdjustSlide(__instance, ref move))
            {
                return true;
            }

            __result = false;
            return false;
        }
    }
}
#endif
