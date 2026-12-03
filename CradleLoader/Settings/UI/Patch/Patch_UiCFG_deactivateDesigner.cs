using HarmonyLib;
using nel;
using CradleLoader.Settings;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// 设置界面收起时清掉搜索查询、还原被过滤的行，标题画面顺带收起搜索框窗口。
    /// 去按键设置页也会路过这里并清空搜索，是刻意的取舍（回来靠 <see cref="Patch_UiCFG_resume"/> 重建）。
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.deactivateDesigner))]
    internal static class Patch_UiCFG_deactivateDesigner
    {
        /// <summary>停在模组设置页时先退回第一页，原版随后记下的"上次选中"才落在第一页上。</summary>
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
