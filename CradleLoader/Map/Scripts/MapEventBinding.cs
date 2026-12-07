#nullable enable
using System;

namespace CradleLoader.Map.Scripts
{
    /// <summary>A registered map event. Created by <see cref="MapAPI.Scripts.On"/> or <see cref="CLMapEventAttribute"/>.</summary>
    public sealed class MapEventBinding
    {
        internal MapEventBinding(int id, string mapKey, MapEventTrigger trigger, string? lpKey, string? checkDescription, string owner, Action<MapEventContext> handler)
        {
            Id = id;
            MapKey = mapKey;
            Trigger = trigger;
            LpKey = lpKey;
            CheckDescription = checkDescription;
            Owner = owner;
            Handler = handler;
        }

        /// <summary>Registration number, increasing within the process; written as the <c>CL_MAP_EVENT</c> argument in the generated script.</summary>
        internal int Id { get; }

        /// <summary>Map key.</summary>
        public string MapKey { get; }

        /// <summary>Trigger.</summary>
        public MapEventTrigger Trigger { get; }

        /// <summary>Marker key; null for <see cref="MapEventTrigger.Enter"/>.</summary>
        public string? LpKey { get; }

        /// <summary>Key of the inspect hint text; null when empty.</summary>
        public string? CheckDescription { get; }

        /// <summary>Registrant: the mod name, or the assembly name if unavailable.</summary>
        public string Owner { get; }

        /// <summary>Number of times the handler has run.</summary>
        public int HitCount { get; internal set; }

        /// <summary>Most recent error: an exception thrown by the handler, a script parse failure, or the marker not found after entering the map. null when there is no error.</summary>
        public string? LastError { get; internal set; }

        internal Action<MapEventContext> Handler { get; }
    }
}
