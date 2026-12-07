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
        internal IReadOnlyList<MapDebugRegistration> Registrations;
        /// <summary>Directed routes of the connection graph, each "map/marker -&gt; map/marker".</summary>
        internal IReadOnlyList<string> Routes;
        internal IReadOnlyList<string> SkippedLinks;
        internal IReadOnlyList<MapDebugReplacement> Replacements;
        /// <summary>Element kinds registered with [CLMapElement], each "prefix  display name  (mod)".</summary>
        internal IReadOnlyList<string> ElementKinds;
        /// <summary>Custom elements in the current map, each "layer/key  class name  player inside".</summary>
        internal IReadOnlyList<string> LiveElements;
        /// <summary>C# map events ([CLMapEvent] and MapAPI.Scripts.On), one per line, with hit count and last error.</summary>
        internal IReadOnlyList<string> ScriptBindings;
    }

    /// <summary>A replacement rule registered with [MapAPI.Replace]. State is Active, Shadowed (overridden by a rule on the same key) or Disposed.</summary>
    internal sealed class MapDebugReplacement
    {
        internal string Key;
        internal string Owner;
        internal int Priority;
        internal string State;
        internal bool ReplacesScript;
        internal string LastError;
    }

    /// <summary>A map registered with [CLCmap]. Installed means it is installed in this world.</summary>
    internal sealed class MapDebugRegistration
    {
        internal string Key;
        internal string Owner;
        internal bool Installed;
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
