using System;

namespace CradleLoader.Res
{
    /// <summary>资源租约；<see cref="IDisposable.Dispose"/> 减少引用计数，归零时卸载资源。重复 Dispose 无害。</summary>
    public interface IResourceLease<out T> : IDisposable
    {
        /// <summary>租到的资源的身份。</summary>
        ResourceId Id { get; }

        /// <summary>已释放时抛 <see cref="ObjectDisposedException"/>。找不到、加载失败在取得租约时就抛出了。</summary>
        T Value { get; }

        /// <summary>这份租约是否已 <c>Dispose()</c>。</summary>
        bool IsDisposed { get; }
    }
}
