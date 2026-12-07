using System;
using System.Collections.Generic;
using CradleLoader.Map.Authoring;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// Installs the registered maps used by the connection graph when the world is ready. Called after <c>NelM2DBase.LoadAfter</c>, when the big map list is filled and the first map has not been entered yet.
    /// </summary>
    [HarmonyPatch(typeof(NelM2DBase), nameof(NelM2DBase.LoadAfter))]
    internal static class Patch_NelM2DBase_LoadAfter_MapConnections
    {
        [HarmonyPostfix]
        static void Postfix(NelM2DBase __instance)
        {
            try
            {
                MapRuntime.OnWorldReady(__instance);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Map world-ready installation");
            }
        }
    }

    /// <summary>
    /// Edge exits of registered maps. Vanilla <c>WholeMapItem.getDepertureRect(SrcMp, aim, jump_key)</c> looks up the WMItem on the big map by SrcMp and returns null for custom maps.
    /// This builds a rectangle from the connection graph: landing point = the target map's <c>Exit&lt;opposite&gt;_&lt;name&gt;</c>, direction = the source exit's aim.
    /// Takes over only when SrcMp is a registered map and the connection graph has the route; when the target map is not in the map list an error is logged and vanilla runs.
    /// </summary>
    [HarmonyPatch(typeof(WholeMapItem), nameof(WholeMapItem.getDepertureRect), new[] { typeof(Map2d), typeof(int), typeof(string) })]
    internal static class Patch_WholeMapItem_getDepertureRect_MapConnections
    {
        static readonly HashSet<string> reportedMissingTargets = new(StringComparer.Ordinal);

        [HarmonyPrefix]
        static bool Prefix(Map2d SrcMp, int aim, string jump_key, ref WholeMapItem.WMTransferPoint.WMRectItem __result)
        {
            try
            {
                if (SrcMp == null || jump_key == null || aim < 0 || aim > 3) return true;
                if (MapRegistry.Find(SrcMp.key) == null) return true;

                string lp = "Exit" + "LTRB"[aim] + "_" + jump_key;
                CmapcRoute route = MapRegistry.FindRoute(SrcMp.key, lp);
                if (route == null) return true;
                if (!CmapcEndpoints.TryParseEdge(route.ToLp, out _, out string landingName)) return true;

                Map2d target = M2DBase.Instance?.getMapObject().Get(route.ToMap);
                if (target == null)
                {
                    if (reportedMissingTargets.Add(route.ToMap))
                    {
                        Errors.ErrorLog.ReportContent(MapRegistry.OwnerOfRoute(route), $"[CradleLoader.Map] {lp} of {SrcMp.key} leads to '{route.ToMap}', which is not in the game's map list. The original lookup is used.");
                    }
                    return true;
                }

                __result = new WholeMapItem.WMTransferPoint.WMRectItem(landingName, aim, target);
                return false;
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Map connection departure");
                return true;
            }
        }
    }
}
