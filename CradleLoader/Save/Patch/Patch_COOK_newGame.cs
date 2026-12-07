using System;
using HarmonyLib;
using nel;

namespace CradleLoader.Save.Patch
{
    /// <summary>On a new game, all mod save data is reset to initial values. The game also calls <c>COOK.newGame</c> before entering the game scene and after a failed load.</summary>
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
