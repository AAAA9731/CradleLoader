using System;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// The <c>NelM2DBase</c> constructor sets <c>FnCreateLp</c> to the vanilla factory. This wraps it after construction: registered prefixes first, everything else back to vanilla.
    /// The marker container of each map layer copies this delegate, so this must happen before maps are read.
    /// </summary>
    [HarmonyPatch(typeof(NelM2DBase), MethodType.Constructor, new[] { typeof(M2ImageContainer), typeof(bool) })]
    internal static class Patch_NelM2DBase_ctor_MapElements
    {
        [HarmonyPostfix]
        static void Postfix(NelM2DBase __instance)
        {
            try
            {
                M2LabelPoint.FnCreateLp original = __instance.FnCreateLp;
                __instance.FnCreateLp = (cmd, lay) => MapElementRegistry.TryCreate(cmd, lay) ?? original(cmd, lay);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Map.Elements label point factory");
            }
        }
    }
}
