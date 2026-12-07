using System;
using HarmonyLib;
using m2d;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// Vanilla prepares atlas folders from a map's IMGDIR (and each image element's folder). A mod image folder not yet registered in this world is registered first,
    /// see <see cref="MapCustomImages.OnPrepareDirectory"/>. Other folders only cost one extra prefix comparison.
    /// </summary>
    [HarmonyPatch(typeof(M2ImageAtlas), nameof(M2ImageAtlas.prepareChipImageDirectory), new[] { typeof(string), typeof(bool) })]
    internal static class Patch_M2ImageAtlas_prepareChipImageDirectory_MapCustomImages
    {
        [HarmonyPrefix]
        static void Prefix(M2ImageAtlas __instance, string dirname)
        {
            try
            {
                MapCustomImages.OnPrepareDirectory(__instance, dirname);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Map custom map images");
            }
        }
    }
}
