using System;
using HarmonyLib;
using nel;
using PixelLiner.PixelLinerLib;

namespace CradleLoader.Save.Patch
{
    /// <summary>
    /// Both manual saves and autosaves serialize through <c>COOK.createBinary</c>; mod save data is appended after the vanilla data here.
    /// The game's load returns after reading its own last field without checking for the end, so the appended part is invisible to the game.
    /// </summary>
    /// <remarks>Priority First: postfixes other mods attach here see the final length after appending.</remarks>
    [HarmonyPatch(typeof(COOK), nameof(COOK.createBinary),
        new[] { typeof(ByteArray), typeof(SVD.sFile), typeof(NelM2DBase), typeof(bool), typeof(bool) })]
    internal static class Patch_COOK_createBinary
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        static void Postfix(ByteArray __result)
        {
            if (__result == null)
            {
                return;
            }

            try
            {
                // The whole container is built in memory first and written in one go, so the vanilla data is unaffected on error.
                byte[] container = SaveRuntime.BuildContainer();
                __result.position = __result.Length;
                __result.writeBytes(container);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "appending mod save data to the vanilla save");
            }
        }
    }
}
