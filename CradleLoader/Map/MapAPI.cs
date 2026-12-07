using CradleLoader.Map.Internal;
using CradleLoader.Map.Authoring;
using CradleLoader.Map.Scripts;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CradleLoader.Map
{
    /// <summary>Entry point of CradleLoader's custom map features.</summary>
    public static class MapAPI
    {
        /// <summary>Gets the currently open map; <c>null</c> when no map is open (title screen, not in game yet, etc.).</summary>
        public static LiveMap Current => MapRuntime.GetCurrent();

        /// <summary>Compiles the draft into a map, writes it to disk, and switches to it through vanilla async loading. Throws <see cref="InvalidOperationException"/> if the key already exists in this session. Must be called on the main thread after entering the game world; track progress through the returned <see cref="MapTransition"/>.</summary>
        public static MapTransition CreateAndEnter(MapDraft draft)
            => MapRuntime.CreateAndEnter(draft);

        /// <summary>Parses .cmap XML text into an editable <see cref="CmapDocument"/>. Throws <see cref="CmapFormatException"/> on bad format; <paramref name="sourceName"/> is only used in error messages.</summary>
        public static CmapDocument ParseCmap(string xml, string sourceName = ".cmap")
            => CmapDocument.Parse(xml, sourceName);

        /// <summary>Compiles the .cmap, writes it to disk and enters the map; calling again with the same key reinstalls and enters it. The assembly of <paramref name="ownerType"/> owns the map; throws <see cref="InvalidOperationException"/> when the key belongs to another assembly or is loading. Must be called on the main thread after entering the game world.</summary>
        public static MapTransition LoadAndEnterCmap(CmapDocument document, Type ownerType)
            => MapRuntime.LoadAndEnterCmap(document, ownerType, document?.ToXml());

        /// <summary>Parses .cmap XML text and enters it as in <see cref="LoadAndEnterCmap(CmapDocument, Type)"/>. Throws <see cref="CmapFormatException"/> if the XML is invalid.</summary>
        public static MapTransition LoadAndEnterCmap(string xml, Type ownerType, string sourceName = ".cmap")
        {
            CmapDocument document = CmapDocument.Parse(xml, sourceName);
            return MapRuntime.LoadAndEnterCmap(document, ownerType, xml);
        }

        /// <summary>
        /// Exports a full scene PNG by game map ID. If the target is not the current map, the game's own async transition is used first by default;
        /// after the call returns, watch the result through <see cref="MapPngExport.Status"/> or <see cref="MapPngExport.Finished"/>.
        /// </summary>
        public static MapPngExport ExportMapPng(
            string mapId,
            string outputPath,
            MapPngExportOptions options = null)
            => MapPngExportRuntime.Start(mapId, outputPath, options);

        /// <summary>Map events written in C# (entering a map, inspecting a marker, stepping onto a marker), alongside .cmd. Register in code with <c>Scripts.On</c> and list all registrations with <c>Scripts.Bindings</c>; or put <see cref="CLMapEventAttribute"/> on a static method.</summary>
        public static class Scripts
        {
            /// <summary>Registers a map event in code; calling <see cref="IDisposable.Dispose"/> on the returned object removes it. Must be called on the main thread. Takes effect the next time the map's script is generated, i.e. the next time the map is entered; a map already entered does not change.</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static IDisposable On(string mapKey, MapEventTrigger trigger, string lpKey, Action<MapEventContext> handler)
                => MapScripts.On(mapKey, trigger, lpKey, handler, Assembly.GetCallingAssembly());

            /// <summary>All registrations (attribute and code), for debugging.</summary>
            public static IReadOnlyList<MapEventBinding> Bindings => MapScripts.Bindings;
        }

        /// <summary>
        /// Replaces a game map (vanilla or a registered custom map) with a .cmap. The replacement applies when the map body is read; game files are not changed.
        /// The owner is the calling assembly.
        /// </summary>
        public static class Replace
        {
            /// <summary>
            /// Replaces map <paramref name="key"/> with <paramref name="document"/>. The document is copied at registration; later changes do not affect the rule.
            /// When the document's <c>Key</c> differs from <paramref name="key"/>, the document key is ignored and an Info is logged. Must be called on the main thread.
            /// Throws <see cref="CmapFormatException"/> when the document is invalid.
            /// </summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static MapReplacement Map(string key, CmapDocument document, int priority = 0)
                => MapReplaceRegistry.Add(key, document, priority, Assembly.GetCallingAssembly());

            /// <summary>Parses <paramref name="cmapXml"/> and registers it as in <see cref="Map(string, CmapDocument, int)"/>. Throws <see cref="CmapFormatException"/> if the XML fails to parse.</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static MapReplacement Map(string key, string cmapXml, int priority = 0, string sourceName = ".cmap")
            {
                Assembly caller = Assembly.GetCallingAssembly();
                CmapDocument document = CmapDocument.Parse(cmapXml, sourceName);
                return MapReplaceRegistry.Add(key, document, priority, caller);
            }

            /// <summary>All registered rules in registration order, including overridden and released ones.</summary>
            public static IReadOnlyList<MapReplacement> Rules => MapReplaceRegistry.Snapshot();
        }
    }
}
