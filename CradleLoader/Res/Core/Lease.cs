using System;
using System.Threading;
using CradleLoader.Res.Runtime;

namespace CradleLoader.Res.Core
{
    /// <summary><see cref="IResourceLease{T}"/> 的实现。加载是同步的，失败在取用时就抛出、不进缓存，所以拿到的租约一定有值。</summary>
    internal sealed class Lease<T> : IResourceLease<T>
    {
        private readonly ResourceCacheEntry entry;
        private int disposedFlag; // 0 = 活跃, 1 = 已释放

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
            // CAS 只可能成功一次，保证重复 Dispose（using/手动/终结器）无害。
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

            // 终结器线程不能直接触碰非线程安全的 ResourceCache；把减引用计数动作排到主线程（ResPump 每帧 Drain）执行。
            try
            {
                Plugin.Logger.LogWarning($"[CradleLoader.Res] Detected an unreleased lease (reclaimed by the finalizer): {entry.Id}");
            }
            catch
            {
                // 终结器里绝不能再抛异常。
            }

            MainThreadDispatcher.Enqueue(() => ResourceCache.Release(entry));
        }
    }
}
