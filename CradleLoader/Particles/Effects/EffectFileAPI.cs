using System.Collections.Generic;
using System.Reflection;

namespace CradleLoader.Particles.Effects
{
    /// <summary>.ceffect file registration. Usually no manual call is needed: CradleLoader scans mod assemblies for EmbeddedResource automatically.</summary>
    public sealed class EffectFileAPI
    {
        internal EffectFileAPI() { }

        /// <summary>
        /// Explicitly registers one embedded .ceffect. Must be called before CradleLoader seals the catalog in its Start phase (a mod's Awake is fine). Throws InvalidOperationException after sealing.
        /// When virtualName is empty, the last segment of the resource name (without .ceffect) is used as the file name.
        /// </summary>
        public void RegisterEmbedded(Assembly owner, string resourceName, string virtualName = null) =>
            EffectFileRegistry.Instance.RegisterEmbedded(owner, resourceName, virtualName);

        /// <summary>The sealed catalog of files sent to the vanilla loader; empty before sealing.</summary>
        public IReadOnlyList<EffectFileRecord> Registered => EffectFileRegistry.Instance.Files;

        /// <summary>Whether the catalog is sealed. No more registration after sealing.</summary>
        public bool IsSealed => EffectFileRegistry.Instance.IsSealed;
    }
}
