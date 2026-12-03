using HarmonyLib;
using nel.gm;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// ESC 菜单的设置分类会把 <c>UiCFG</c> 实例暂存起来，下次打开直接复用。期间若有别的设置界面新建过
    /// （FATAL 场景里点"设置"），CradleLoader 的界面状态已经归了那个界面，复用的旧实例上的模组设置页、搜索登记都对不上了。
    /// 这里在打开前检查：状态不归这个实例，就让原版先把暂存的界面整个释放掉，接着原版会照常新建一个，状态随之重建。
    /// </summary>
    [HarmonyPatch(typeof(UiGMCCfg), nameof(UiGMCCfg.initAppearMain))]
    internal static class Patch_UiGMCCfg_initAppearMain
    {
        static void Prefix(UiGMCCfg __instance)
        {
            if (__instance.EditCfg != null && !ReferenceEquals(CLSettingsScreen.Owner, __instance.EditCfg))
            {
                __instance.releaseEvac();
            }
        }
    }
}
