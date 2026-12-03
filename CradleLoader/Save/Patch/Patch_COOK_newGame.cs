using System;
using HarmonyLib;
using nel;

namespace CradleLoader.Save.Patch
{
    /// <summary>新游戏时全部模组存档数据换成初始值。原版进游戏场景前、读档失败后也会调 <c>COOK.newGame</c>。</summary>
    [HarmonyPatch(typeof(COOK), nameof(COOK.newGame), new[] { typeof(NelM2DBase), typeof(bool) })]
    internal static class Patch_COOK_newGame
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        static void Postfix()
        {
            try
            {
                SaveRuntime.ResetForNewGame();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "resetting mod save data for a new game");
            }
        }
    }
}
