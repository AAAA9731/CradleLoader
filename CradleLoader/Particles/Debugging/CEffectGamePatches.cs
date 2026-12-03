using System;
using HarmonyLib;
using CradleLoader.Particles.Effects;
using UnityEngine.InputSystem;
using XX;

namespace CradleLoader.Particles.Debugging
{
    // 0.30 起 getParticleScript 多了 (KeyValuePair<MTI, string>) 重载；必须写明参数，否则 Harmony 因重载歧义拒绝打补丁。
    [HarmonyPatch(typeof(EfParticleManager), "getParticleScript", new[] { typeof(string) })]
    internal static class CEffectParticleScriptPatch
    {
        internal const string ProductionRuntimeFile = "__cl_ceffect_runtime";
        internal const string DebugRuntimeFile = "__cl_ceffect_debug_runtime";

        private static bool Prefix(string name, ref string __result)
        {
            if (string.Equals(name, DebugRuntimeFile, StringComparison.Ordinal))
            {
                __result = CEffectDebugStore.RuntimeText;
                return false;
            }

            if (string.Equals(name, ProductionRuntimeFile, StringComparison.Ordinal))
            {
                __result = EffectFileRegistry.Instance.RuntimeText;
                return false;
            }

            if (CEffectDebugRuntime.IsEnabled && CEffectDebugStore.TryGetText(name, out string debugText))
            {
                __result = debugText;
                return false;
            }

            if (!EffectFileRegistry.Instance.TryGetText(name, out string registeredText))
                return true;

            __result = registeredText;
            return false;
        }
    }

    /// <summary>粒子调试启用时独占无修饰键 F9，避免原版 ActiveDebugger 同帧触发文本重载。</summary>
    [HarmonyPatch(typeof(ActiveDebugger), "runIRD")]
    internal static class CEffectF9Patch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!CEffectDebugRuntime.IsEnabled || !IN.getKD(Key.F9) || KEY.getModifier() != MODIF.NONE)
                return true;

            __result = true;
            return false;
        }
    }
}
