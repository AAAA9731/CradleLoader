using System;
using System.Collections.Generic;

namespace CradleLoader.Res
{
    /// <summary>Entry point for mod resources (images, audio, video, PXLS, etc.), from <see cref="CLAPI.Res"/>. Whether the game's own assets are ready is on <see cref="CLAPI.Game.Assets"/>.</summary>
    public sealed class ResAPI
    {
        internal ResAPI() { }

        private readonly Dictionary<string, ModResources> registry = new Dictionary<string, ModResources>();

        /// <summary>Gets (or creates) a mod's resource handle; the same <paramref name="modId"/> always returns the same instance, which the global PXLS title namespace relies on to avoid collisions.</summary>
        public ModResources For(string modId)
        {
            if (string.IsNullOrEmpty(modId))
            {
                throw new ArgumentException("modId cannot be empty.", nameof(modId));
            }

            if (!registry.TryGetValue(modId, out ModResources resources))
            {
                resources = new ModResources(modId);
                registry[modId] = resources;
            }

            return resources;
        }

        /// <summary>Another mod's registered handle, for borrowing resources across mods; returns false if not registered.</summary>
        public bool TryGet(string modId, out ModResources resources) => registry.TryGetValue(modId, out resources);
    }
}
