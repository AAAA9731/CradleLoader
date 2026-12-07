using System;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// Finalization point of the vanilla async load queue: the whole queue is cleared here and only the newest map to enter is entered (possibly none).
    /// Transition or export targets still waiting after that were dropped.
    /// </summary>
    [HarmonyPatch(typeof(M2DBase), nameof(M2DBase.loadMapAsyncFinalize), new[] { typeof(Map2d) })]
    internal static class Patch_M2DBase_loadMapAsyncFinalize_MapTransitions
    {
        [HarmonyPostfix]
        static void Postfix(M2DBase __instance, Map2d Mp_Next)
        {
            try
            {
                // When the texture atlas is not ready, vanilla returns early, keeps the queue as is, and tries again next frame.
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

    /// <summary>Entry of world unload (returning to the title, rebuilding the scene); vanilla does not clear the load queue, it just discards it all.</summary>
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
