using System;

namespace CradleLoader.Map
{
    /// <summary>Thrown when a <see cref="LiveMap"/> is no longer the current map.</summary>
    public sealed class InvalidLiveMapException : InvalidOperationException
    {
        internal InvalidLiveMapException(string key)
            : base($"This live map is no longer current: {key ?? "<unknown>"}.") { }
    }

    /// <summary>Thrown when a <see cref="LiveMapElement"/> is no longer valid.</summary>
    public sealed class InvalidMapElementException : InvalidOperationException
    {
        internal InvalidMapElementException()
            : base("This map element was removed or its map is no longer current.") { }
    }
}
