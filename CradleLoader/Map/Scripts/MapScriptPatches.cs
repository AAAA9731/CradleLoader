#nullable enable
using System;
using HarmonyLib;
using m2d;

namespace CradleLoader.Map.Scripts
{
    /// <summary>
    /// 地图进入 NORMAL 模式时，若该地图有地图事件登记，把生成的脚本接在 <c>.cmd</c> 正文后面，再交给 <c>prepareCommand</c> 或 <c>reloadCommand</c>。
    /// 没有登记的地图直接走原版。
    /// </summary>
    [HarmonyPatch(typeof(M2DBase), nameof(M2DBase.readMapEventContent), new[] { typeof(Map2d), typeof(bool) })]
    internal static class Patch_M2DBase_readMapEventContent_MapScripts
    {
        [HarmonyPrefix]
        static bool Prefix(Map2d M, bool reloading)
        {
            MapScriptRevision.MarkBuilt(M);
            string data;
            try
            {
                string? generated = MapScriptRegistry.BuildScript(M);
                if (generated == null) return true;
                data = M2DBase.readMapEventContent(M.key) + "\n" + generated;
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Map event script generation");
                return true;
            }

            if (reloading)
            {
                M.reloadCommand(data);
            }
            else
            {
                M.prepareCommand(data);
            }
            return false;
        }
    }
}
