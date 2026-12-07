using System;

namespace CradleLoader.Res.Core
{
    /// <summary>One entry in the <see cref="ResourceCache"/> table.</summary>
    internal sealed class ResourceCacheEntry
    {
        internal ResourceId Id;

        /// <summary>The loaded object: byte[], Texture2D, MImage, PxlsCharacterHandle, AudioClip or VideoHandle.</summary>
        internal object Value;

        internal int RefCount;

        /// <summary>Cleanup action run when the reference count reaches zero (for example destroying the Texture2D).</summary>
        internal Action Unloader;
    }
}
