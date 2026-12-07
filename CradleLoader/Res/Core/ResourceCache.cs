using System;
using System.Collections.Generic;

namespace CradleLoader.Res.Core
{
    /// <summary>
    /// Global resource cache table (<see cref="ResourceId"/> → <see cref="ResourceCacheEntry"/>); failed loads are not cached and the next call retries.
    /// Unloads as soon as the reference count reaches zero; all changes must happen on the main thread (the <see cref="Lease{T}"/> finalizer forwards to the main thread).
    /// </summary>
    internal static class ResourceCache
    {
        private static readonly Dictionary<ResourceId, ResourceCacheEntry> entries =
            new Dictionary<ResourceId, ResourceCacheEntry>();

        /// <summary>Gets or creates a cache entry and returns a lease; <paramref name="loader"/> is called once only when the entry is missing, synchronously returning the value plus an unload action; exceptions propagate unchanged and nothing is cached.</summary>
        internal static IResourceLease<T> AcquireSync<T>(ResourceId id, Func<(T Value, Action Unloader)> loader)
        {
            if (!entries.TryGetValue(id, out ResourceCacheEntry entry))
            {
                (T value, Action unloader) = loader();
                entry = new ResourceCacheEntry
                {
                    Id = id,
                    Value = value,
                    Unloader = unloader,
                };
                entries[id] = entry;
            }

            entry.RefCount++;
            return new Lease<T>(entry);
        }

        /// <summary>Called by <see cref="Lease{T}.Dispose"/>; main thread only.</summary>
        internal static void Release(ResourceCacheEntry entry)
        {
            entry.RefCount--;
            if (entry.RefCount > 0)
            {
                return;
            }

            entries.Remove(entry.Id);

            try
            {
                entry.Unloader?.Invoke();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, $"unloading resource {entry.Id}");
            }
        }
    }
}
