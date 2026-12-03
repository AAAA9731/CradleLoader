using HarmonyLib;
using nel;
using CradleLoader.Settings;

namespace CradleLoader.Settings.UI.Patch
{
    /// <summary>
    /// <c>UiCFG</c> 被拆掉时松开搜索过滤对界面对象的引用，避免静态字段攥着已销毁的 Unity 对象导致假 null。
    /// 只在拆的正是当前状态的主人时才清（见 <see cref="CLSettingsScreen.Owner"/>），拆别的界面不能把正在用的状态清掉。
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
