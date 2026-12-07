using System;
using System.Reflection;
using CradleLoader.Map.Authoring;
using CradleLoader.Map.Internal;
using m2d;

namespace CradleLoader.Map
{
    /// <summary>
    /// Handle to a map replacement rule, returned by the registration methods of <see cref="MapAPI.Replace"/>.
    /// The rule's document is copied at registration; the rule is inactive after <see cref="Dispose"/>.
    /// </summary>
    public sealed class MapReplacement : IDisposable
    {
        internal MapReplacement(string key, string owner, Assembly ownerAssembly, int priority, CmapDocument document)
        {
            Key = key;
            Owner = owner;
            OwnerAssembly = ownerAssembly;
            Priority = priority;
            Document = document;
        }

        /// <summary>Key of the map being replaced.</summary>
        public string Key { get; }

        /// <summary>Mod name of the registering assembly (the assembly name if unavailable).</summary>
        public string Owner { get; }

        /// <summary>Priority: on the same key the higher value wins; on a tie, the later registration wins.</summary>
        public int Priority { get; }

        /// <summary><c>true</c> when the document has a script; the map script (<c>.cmd</c>) is then replaced by it too.</summary>
        public bool ReplacesScript => !string.IsNullOrEmpty(Document.Script);

        /// <summary>Not released, and the winning rule for its key.</summary>
        public bool IsActive => !IsDisposed && MapReplaceRegistry.WinnerOf(Key) == this;

        /// <summary>true after <see cref="Dispose"/>.</summary>
        public bool IsDisposed { get; private set; }

        /// <summary>Message of the most recent compile failure; cleared after a successful compile.</summary>
        public string LastError { get; internal set; }

        /// <summary>Releases the rule; idempotent. Must be called on the main thread.</summary>
        public void Dispose() => MapReplaceRegistry.Dispose(this);

        internal CmapDocument Document { get; }

        /// <summary>Registering assembly; mod images in the document (<c>res:</c>) are read from its Res folder.</summary>
        internal Assembly OwnerAssembly { get; }

        internal void MarkDisposed() => IsDisposed = true;

        // Compile result cache: compiled once per world, recompiled against the new m2d after a world change.
        internal byte[] CachedBody;
        internal M2DBase CachedFor;
    }
}
