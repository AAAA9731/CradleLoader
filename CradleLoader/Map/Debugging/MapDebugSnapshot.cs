using System;
using System.Collections.Generic;
using CradleLoader.Map.Authoring;

namespace CradleLoader.Map.Debugging
{
    internal sealed class MapDebugSnapshot
    {
        internal string CurrentKey;
        internal string Activity;
        internal DateTime CapturedAt;
        internal IReadOnlyList<MapDebugEntry> Maps;
    }

    internal sealed class MapDebugEntry
    {
        internal string Key;
        internal string Owner;
        internal string Xml;
        internal CmapDocument Document;
        internal bool IsCurrent;
        internal bool IsLoading;
    }
}
