using System;

namespace CradleLoader.Map
{
    /// <summary>表示 <see cref="LiveMap"/> 已不是当前地图时抛出的异常。</summary>
    public sealed class InvalidLiveMapException : InvalidOperationException
    {
        internal InvalidLiveMapException(string key)
            : base($"This live map is no longer current: {key ?? "<unknown>"}.") { }
    }

    /// <summary>表示 <see cref="LiveMapElement"/> 已失效时抛出的异常。</summary>
    public sealed class InvalidMapElementException : InvalidOperationException
    {
        internal InvalidMapElementException()
            : base("This map element was removed or its map is no longer current.") { }
    }
}
