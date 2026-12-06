using System;
using System.Collections.Generic;
using CradleLoader.Map.Authoring;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// 世界就绪时安装连接图涉及的登记图。在 <c>NelM2DBase.LoadAfter</c> 执行完后调用，此时大地图列表已填好，第一张图尚未进入。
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
    /// 登记图的边缘出口。原版 <c>WholeMapItem.getDepertureRect(SrcMp, aim, jump_key)</c> 按 SrcMp 找大地图上的 WMItem，自定义地图没有时返回 null。
    /// 这里按连接图造一个矩形：落点 = 目标图的 <c>Exit&lt;对边&gt;_&lt;名字&gt;</c>，方向 = 源出口的 aim。
    /// 只接管 SrcMp 是登记图、且连接图里有这条路线的情况；目标图不在地图列表里时记错误并走原版。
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
