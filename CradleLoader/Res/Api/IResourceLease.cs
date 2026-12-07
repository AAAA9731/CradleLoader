using System;

namespace CradleLoader.Res
{
    /// <summary>A resource lease; <see cref="IDisposable.Dispose"/> decrements the reference count and unloads the resource at zero. Disposing twice is harmless.</summary>
    public interface IResourceLease<out T> : IDisposable
    {
        /// <summary>Identity of the leased resource.</summary>
        ResourceId Id { get; }

        /// <summary>Throws <see cref="ObjectDisposedException"/> once disposed. Not-found and load failures already throw when the lease is acquired.</summary>
        T Value { get; }

        /// <summary>Whether this lease has been <c>Dispose()</c>d.</summary>
        bool IsDisposed { get; }
    }
}
