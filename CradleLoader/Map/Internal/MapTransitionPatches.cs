using System;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// 原版异步加载队列的收尾点：这里把整个队列清掉，只进最新一张要进的图（可能一张都不进）。
    /// 清掉之后还在等的转场/导图目标就是被丢下了。
    /// </summary>
    [HarmonyPatch(typeof(M2DBase), nameof(M2DBase.loadMapAsyncFinalize), new[] { typeof(Map2d) })]
    internal static class Patch_M2DBase_loadMapAsyncFinalize_MapTransitions
    {
        [HarmonyPostfix]
        static void Postfix(M2DBase __instance, Map2d Mp_Next)
        {
            try
            {
                // 贴图集还没就绪时原版会提前返回、队列原样保留，下一帧再来。
                if (!__instance.isLoaderLoading())
                {
                    MapRuntime.OnLoadingFinished(__instance, Mp_Next);
                    MapPngExportRuntime.OnLoadingFinished(__instance, Mp_Next);
                }
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Map transition bookkeeping");
            }
        }
    }

    /// <summary>世界卸载（回标题、重建场景）的入口；原版不会清空加载队列，只是整个丢掉。</summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.destruct), new[] { typeof(bool) })]
    internal static class Patch_NelM2DBase_destruct_MapTransitions
    {
        [HarmonyPrefix]
        static void Prefix(NelM2DBase __instance)
        {
            try
            {
                MapRuntime.OnWorldDestructing(__instance);
                MapPngExportRuntime.OnWorldDestructing(__instance);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Map transition bookkeeping");
            }
        }
    }
}
