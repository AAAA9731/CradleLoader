using System.Linq;
using System.Reflection;
using CradleLoader.Particles.Effects;
using UnityEngine;
using XX;

namespace CradleLoader.Particles
{
    /// <summary>Custom particles and effects: registers .ceffect files embedded in mods and hands them to the vanilla particle loader.</summary>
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
                    // For the 0.30 parameters see CEffectParticleScriptPatch.
                    EfParticleManager.addAdditionalFile(CEffectParticleScriptPatch.ProductionRuntimeFile, null, null);
#else
                    EfParticleManager.addAdditionalFile(CEffectParticleScriptPatch.ProductionRuntimeFile);
#endif
                    if (EfParticleManager.initted)
                        EfParticleManager.reloadParticleCsv(true);
                    Plugin.Logger.LogInfo($"[CradleLoader.Particles] Registered {snapshot.Files.Count} embedded .ceffect file(s).");
                }
            }, "CradleLoader.Particles .ceffect registration");
        }
    }
}
