// Link-compiled by .work/harness/loaderharness: may use only the base class library (BCL), no game or Unity references.
using System;

namespace CradleLoader.Res
{
    /// <summary>The resource was not found under any registered mount; <see cref="Exception.Message"/> lists every candidate path probed.</summary>
    public sealed class ResourceNotFoundException : Exception
    {
        /// <summary>The resource that was not found.</summary>
        public ResourceId Id { get; }

        /// <summary>Builds from the resource identity and a message; the message should list the candidate paths probed.</summary>
        public ResourceNotFoundException(ResourceId id, string message) : base(message)
        {
            Id = id;
        }
    }

    /// <summary>The resource was found, but parsing/building it failed (corrupt file, wrong format, etc.).</summary>
    public sealed class ResourceLoadException : Exception
    {
        /// <summary>The resource that failed to load.</summary>
        public ResourceId Id { get; }

        /// <summary>Builds from the resource identity, a message and the underlying exception.</summary>
        public ResourceLoadException(ResourceId id, string message, Exception inner = null)
            : base(message, inner)
        {
            Id = id;
        }
    }
}
