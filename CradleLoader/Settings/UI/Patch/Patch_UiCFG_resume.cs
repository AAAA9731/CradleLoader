using HarmonyLib;
using nel;
using CradleLoader.Settings;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// 重新打开设置界面时把设置项当前值拨回控件显示，并重拍回滚快照。
    /// 需要这一步是因为 ESC 菜单的设置分类（<c>UiGMCCfg</c>）里的 <c>UiCFG</c> 只在第一次打开时 new、之后每次打开都靠 <c>resume()</c> 复用，界面可能还留着旧显示；
    /// 标题画面每次进设置都新建，只有从按键设置页退回来才走 <c>resume()</c>。
    /// 从按键设置页退回来也走 <c>resume()</c>，但那是同一次编辑的中途，不重拍快照，否则点"取消"时模组设置回滚不到进入时的值。
    /// </summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.resume))]
    internal static class Patch_UiCFG_resume
    {
        /// <summary>保险：收起时没能退出模组设置页的话，重新打开前退回第一页。</summary>
        static void Prefix(UiCFG __instance, out bool __state)
        {
            // 原版 resume() 会把状态改成 INITTED，得先在这里记下是不是从按键设置页回来。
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

            // 标题画面从按键设置页退回来时把搜索框亮回来；ESC 菜单的搜索框跟菜单一起收放，无需处理。
            if (__instance.is_title)
            {
                SettingsSearchWindow.Resume();
            }
        }
    }
}
