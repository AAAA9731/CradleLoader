using HarmonyLib;
using nel;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>当前页是模组设置页时，换页后的导航连接改由 <see cref="ModSettingsPage.Relink"/> 处理。</summary>
    [HarmonyPatch(typeof(UiCFG), nameof(UiCFG.MainBoxRelink))]
    internal static class Patch_UiCFG_MainBoxRelink
    {
        static bool Prefix(UiCFG __instance) => !ModSettingsPage.Relink(__instance);
    }
}
