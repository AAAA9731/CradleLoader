using System;
using HarmonyLib;
using m2d;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// 原版按地图的 IMGDIR（以及每个图片元素的目录）准备图集目录。模组图片的目录本世界还没登记时先登记，
    /// 见 <see cref="MapCustomImages.OnPrepareDirectory"/>。别的目录只多一次前缀比较。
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
