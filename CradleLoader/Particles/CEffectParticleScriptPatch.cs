using System;
using HarmonyLib;
using CradleLoader.Particles.Effects;
using XX;

namespace CradleLoader.Particles
{
    // Since 0.30 getParticleScript has a (KeyValuePair<MTI, string>) overload, so the parameters are spelled out here; otherwise Harmony refuses to patch because of the ambiguous overload.
    // When addAdditionalFile's MTI is null, the game takes this string overload, which is where the runtime file is intercepted.
    // Only the merged runtime file is intercepted: all mod .ceffect files are merged into it. Intercepting by mod file name would wholly replace vanilla files with the same name (magic, item, ui, etc.).
    [HarmonyPatch(typeof(EfParticleManager), "getParticleScript", new[] { typeof(string) })]
    internal static class CEffectParticleScriptPatch
    {
        internal const string ProductionRuntimeFile = "__cl_ceffect_runtime";

        private static bool Prefix(string name, ref string __result)
        {
            if (string.Equals(name, ProductionRuntimeFile, StringComparison.Ordinal))
            {
                __result = EffectFileRegistry.Instance.RuntimeText;
                return false;
            }

            return true;
        }
    }
}
