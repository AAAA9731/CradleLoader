using System;
using HarmonyLib;
using nel;
using PixelLiner.PixelLinerLib;

namespace CradleLoader.Save.Patch
{
    /// <summary>After the game reads the save, reads mod save data from the end of the same bytes.</summary>
    [HarmonyPatch(typeof(COOK), nameof(COOK.readBinaryContent),
        new[] { typeof(ByteArray), typeof(SVD.sFile), typeof(NelM2DBase) })]
    internal static class Patch_COOK_readBinaryContent
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        static void Postfix(bool __result, ByteArray Ba)
        {
            // When the game's load fails, initGameScene falls back to newGame, which resets everything there.
            if (!__result || Ba == null)
            {
                return;
            }

            try
            {
                // The ByteArray backing array is usually longer than the valid length, so cut at Length.
                if (Ba.Length > int.MaxValue)
                {
                    throw new InvalidOperationException($"The save is {Ba.Length} bytes long, too large to read.");
                }

                SaveRuntime.Load(Ba.bytes, (int)Ba.Length);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "reading mod save data from the vanilla save");
            }
        }
    }
}
