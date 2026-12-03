using System;
using System.Linq;
using System.Reflection;
using CradleLoader.Particles.Debugging;
using CradleLoader.Particles.Effects;
using UnityEngine;
using XX;

namespace CradleLoader.Particles
{
    /// <summary>自定义粒子与特效：注册模组嵌入的 .peffect，并按模组标记决定是否开调试页。</summary>
    internal static class ParticlesModule
    {
        static bool initialized;

        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;

            Assembly[] assemblies = CLAPI.Modules.PluginAssemblies
                .Where(assembly => assembly != null)
                .ToArray();

            CLAPI.Errors.Guard(() =>
            {
                EffectFileRegistry.Instance.ScanEmbedded(assemblies);
                EffectFileSnapshot snapshot = EffectFileRegistry.Instance.Seal();
                if (snapshot.Files.Count != 0)
                {
#if AIC_030_OR_GREATER
                    // 0.30 起多了 MTI 与资源路径；传 null 时走 getParticleScript(key)，即 PEffectParticleScriptPatch 拦截的路径。
                    EfParticleManager.addAdditionalFile(PEffectParticleScriptPatch.ProductionRuntimeFile, null, null);
#else
                    EfParticleManager.addAdditionalFile(PEffectParticleScriptPatch.ProductionRuntimeFile);
#endif
                    if (EfParticleManager.initted)
                        EfParticleManager.reloadParticleCsv(true);
                    Debug.Log($"[CradleLoader.Particles] Registered {snapshot.Files.Count} embedded .peffect file(s).");
                }
            }, "CradleLoader.Particles .peffect registration", typeof(ParticlesModule).Assembly);

            bool enabled = CLAPI.Modules.PluginAssemblies.Any(HasDebugMarker);
            PEffectDebugRuntime.Start(enabled);
        }

        internal static void Shutdown()
        {
            PEffectDebugRuntime.Shutdown();
            if (EffectFileRegistry.Instance.Files.Count != 0)
                EfParticleManager.remAdditionalFile(PEffectParticleScriptPatch.ProductionRuntimeFile);
            EffectFileRegistry.Instance.Reset();
        }

        private static bool HasDebugMarker(Assembly assembly)
        {
            return assembly != null
                && CLAPI.Types.Of(assembly).Any(type => type.GetCustomAttribute<PEffectDebugEnabledAttribute>() != null);
        }
    }
}
