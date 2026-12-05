using System;
using HarmonyLib;
using CradleLoader.Particles.Effects;
using XX;

namespace CradleLoader.Particles
{
    // 0.30 起 getParticleScript 多了 (KeyValuePair<MTI, string>) 重载，这里写明参数，否则 Harmony 因重载歧义拒绝打补丁。
    // addAdditionalFile 的 MTI 为 null 时，原版走的是这个 string 重载，运行时文件由此拦截。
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

            if (!EffectFileRegistry.Instance.TryGetText(name, out string registeredText))
                return true;

            __result = registeredText;
            return false;
        }
    }
}
