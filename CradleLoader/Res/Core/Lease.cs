using System;
using System.Threading;
using CradleLoader.Res.Runtime;

namespace CradleLoader.Res.Core
{
    /// <summary>Implementation of <see cref="IResourceLease{T}"/>. Loading is synchronous and failures throw on acquire without entering the cache, so a lease always has a value.</summary>
    internal sealed class Lease<T> : IResourceLease<T>
    {
        private readonly ResourceCacheEntry entry;
        private int disposedFlag; // 0 = active, 1 = disposed

        internal Lease(ResourceCacheEntry entry)
        {
            this.entry = entry;
        }

        public ResourceId Id => entry.Id;

        public bool IsDisposed => Volatile.Read(ref disposedFlag) != 0;

        public T Value
        {
            get
            {
                if (IsDisposed)
                {
                    throw new ObjectDisposedException(nameof(Lease<T>), $"Lease already released: {entry.Id}");
                }

                return (T)entry.Value;
            }
        }

        public void Dispose()
        {
            // Only the first call swaps 0 for 1; repeated Dispose (using, manual, finalizer) is harmless.
            if (Interlocked.Exchange(ref disposedFlag, 1) != 0)
            {
                return;
            }

            GC.SuppressFinalize(this);
            ResourceCache.Release(entry);
        }

        ~Lease()
        {
            if (Volatile.Read(ref disposedFlag) != 0)
            {
                return;
            }

            // The finalizer thread must not touch the non-thread-safe ResourceCache; queue the decrement to the main thread (ResPump drains it every frame).
            try
            {
                Plugin.Logger.LogWarning($"[CradleLoader.Res] Detected an unreleased lease (reclaimed by the finalizer): {entry.Id}");
            }
            catch
            {
                // Finalizers must not throw.
            }

            MainThreadDispatcher.Enqueue(() => ResourceCache.Release(entry));
        }
    }
}
