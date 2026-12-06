using System;
using HarmonyLib;
using m2d;
using XX;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// 原版读地图本体的入口。每个 <c>Map2d</c> 对象只读一次，命中胜出规则时用编译结果代替 <c>m2d/&lt;key&gt;.tmap</c>。
    /// 编译或写出失败时记入规则的 <see cref="CradleLoader.Map.MapReplacement.LastError"/>，并走原版读取。
    /// </summary>
    [HarmonyPatch(typeof(M2DBase), nameof(M2DBase.readMapBody))]
    internal static class Patch_M2DBase_readMapBody_MapReplacements
    {
        [HarmonyPrefix]
        static bool Prefix(M2DBase __instance, Map2d M, ref CsvReader __result)
        {
            string key = M?.key;
            if (key == null) return true;

            CradleLoader.Map.MapReplacement rule = MapReplaceRegistry.WinnerOf(key);
            MapReplaceRegistry.MarkApplied(key, null);
            if (rule == null) return true;

            try
            {
                byte[] body = MapReplaceRegistry.BodyOf(rule, __instance);
                rule.LastError = null;
                MapReplaceRegistry.MarkApplied(key, rule);
                M.prepareBodyByteArray(body);
                __result = null;
                return false;
            }
            catch (Exception ex)
            {
                rule.LastError = ex.Message;
                CLAPI.Errors.Report(ex, $"CradleLoader.Map replacing map '{key}'");
                return true;
            }
        }
    }

    /// <summary>
    /// 原版读地图脚本（<c>m2d/&lt;key&gt;.cmd</c>）的入口，进图时读一次，<c>@名字</c> 内联也走这里。
    /// 本体实际用的那条规则（<see cref="MapReplaceRegistry.ScriptRuleOf"/>）带脚本时返回规则的脚本，否则读原版文件。
    /// </summary>
    [HarmonyPatch(typeof(M2DBase), nameof(M2DBase.readMapEventContent), new[] { typeof(string) })]
    internal static class Patch_M2DBase_readMapEventContent_MapReplacements
    {
        [HarmonyPrefix]
        static bool Prefix(string key, ref string __result)
        {
            try
            {
                CradleLoader.Map.MapReplacement rule = MapReplaceRegistry.ScriptRuleOf(key);
                if (rule == null || !rule.ReplacesScript) return true;

                __result = rule.Document.Script;
                return false;
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, $"CradleLoader.Map replacing script of '{key}'");
                return true;
            }
        }
    }
}
