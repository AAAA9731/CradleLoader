using HarmonyLib;
using nel;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// 停在模组设置页时接管设置界面的每帧处理：原版此时按取消键会直接关掉整个设置界面，
    /// 这里改成先回左侧列表、再回第一页，见 <see cref="ModSettingsPage.Run"/>。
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
