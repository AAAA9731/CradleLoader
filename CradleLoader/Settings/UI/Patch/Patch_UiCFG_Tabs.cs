#if AIC_030_OR_GREATER
using System;
using HarmonyLib;
using nel;
using XX;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>每个分类页的内容建好之后：登记原版条目与页内按钮供搜索，见 <see cref="SettingsTabs.OnTabContentCreated"/>。</summary>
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

    /// <summary>左右键 / LT RT 切换设置分类时跳过被搜索禁用的页签；只作用于当前设置界面的页签行。</summary>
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
