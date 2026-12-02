using System;
using System.Linq;
using System.Reflection;
using CradleLoader.Components;
using CradleLoader.Particles.Debugging;
using CradleLoader.Particles.Effects;
using UnityEngine;
using XX;

namespace CradleLoader.Particles
{
    /// <summary>自定义粒子与特效能力的组件入口。</summary>
    public sealed class CLParticlesComponent : CLComponent
    {
        public override string Id => "CradleLoader.Particles";
        public override int Order => 900;

        public override void Start()
        {
            Assembly[] assemblies = CLAPI.Modules.ModuleAssemblies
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
            }, "CradleLoader.Particles .peffect registration", typeof(CLParticlesComponent).Assembly);

            bool enabled = CLAPI.Modules.PluginAssemblies.Any(HasDebugMarker);
            PEffectDebugRuntime.Start(enabled);
        }

        public override void Shutdown()
        {
            PEffectDebugRuntime.Shutdown();
            if (EffectFileRegistry.Instance.Files.Count != 0)
                EfParticleManager.remAdditionalFile(PEffectParticleScriptPatch.ProductionRuntimeFile);
            EffectFileRegistry.Instance.Reset();
        }

        private static bool HasDebugMarker(Assembly assembly)
        {
            if (assembly == null)
                return false;

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                // 部分类型加载失败时仍然检查已经加载出来的那些。
                types = ex.Types;
            }

            return types.Any(type => type?.GetCustomAttribute<PEffectDebugEnabledAttribute>() != null);
        }
    }
}
