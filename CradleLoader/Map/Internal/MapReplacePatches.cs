using System;
using HarmonyLib;
using m2d;
using XX;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// Vanilla entry for reading the map body. Each <c>Map2d</c> object reads it only once; when a winning rule matches, the compiled result replaces <c>m2d/&lt;key&gt;.tmap</c>.
    /// Compile or write failures are recorded in the rule's <see cref="CradleLoader.Map.MapReplacement.LastError"/>, and vanilla reading runs.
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
    /// Vanilla entry for reading the map script (<c>m2d/&lt;key&gt;.cmd</c>), read once on entering the map; <c>@name</c> inlining also goes through here.
    /// Returns the rule's script when the rule actually used by the body (<see cref="MapReplaceRegistry.ScriptRuleOf"/>) has one, otherwise reads the vanilla file.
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
