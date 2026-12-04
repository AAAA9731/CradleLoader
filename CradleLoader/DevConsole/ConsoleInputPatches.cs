using HarmonyLib;
using XX;

namespace CradleLoader.DevConsole
{
    /// <summary>
    /// 控制台开着时，原版每帧在 <c>KEY.updatePressing</c> 之后调 <c>clearPress</c>，按键状态清成没按：打字不会让角色走动、攻击、开菜单。
    /// 关掉后仍清，直到按键全部松开（按住不放最多 120 帧），关窗口的 Esc、回车不会漏给游戏。
    /// </summary>
    [HarmonyPatch(typeof(KEY), nameof(KEY.updatePressing))]
    internal static class Patch_KEY_UpdatePressing_DevConsole
    {
        [HarmonyPostfix]
        private static void Postfix(KEY __instance)
        {
            if (ConsoleView.BlocksGameInput)
            {
                __instance.clearPress();
            }
        }
    }
}
