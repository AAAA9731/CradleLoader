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
            Assembly[] assemblies = CLAPI.Modules.PluginAssemblies
                .Concat(CLAPI.Modules.ComponentAssemblies)
                .Where(assembly => assembly != null)
                .Distinct()
                .ToArray();

            try
            {
                EffectFileRegistry.Instance.ScanEmbedded(assemblies);
                EffectFileSnapshot snapshot = EffectFileRegistry.Instance.Seal();
                if (snapshot.Files.Count != 0)
                {
                    EfParticleManager.addAdditionalFile(PEffectParticleScriptPatch.ProductionRuntimeFile);
                    if (EfParticleManager.initted)
                        EfParticleManager.reloadParticleCsv(true);
                    Debug.Log($"[CradleLoader.Particles] Registered {snapshot.Files.Count} embedded .peffect file(s).");
                }
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Particles .peffect registration", typeof(CLParticlesComponent).Assembly);
            }

            bool enabled = CLAPI.Modules.PluginAssemblies.Any(HasDebugMarker);
            PEffectDebugRuntime.Start(enabled);
        }

        public override void Update()
        {
            PEffectDebugRuntime.Update();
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
