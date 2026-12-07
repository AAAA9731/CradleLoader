using HarmonyLib;
using XX;

namespace CradleLoader.DevConsole
{
    /// <summary>
    /// While the console is open, calls <c>clearPress</c> every frame after the game's <c>KEY.updatePressing</c>, so keys read as not pressed: typing does not move the character, attack or open menus.
    /// After closing it keeps clearing until all keys are released (at most 120 frames when held), so the Esc or Enter that closed the window does not leak to the game.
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
