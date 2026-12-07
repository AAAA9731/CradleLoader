#nullable enable
using System;
using HarmonyLib;
using m2d;

namespace CradleLoader.Map.Scripts
{
    /// <summary>
    /// When a map enters NORMAL mode and has map event registrations, the generated script is appended after the <c>.cmd</c> body before it is passed to <c>prepareCommand</c> or <c>reloadCommand</c>.
    /// Maps without registrations go straight to vanilla.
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
