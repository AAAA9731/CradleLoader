#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CradleLoader.Map.Scripts
{
    /// <summary>Registers map events in code and lists all registrations. Accessed through <c>MapAPI.Scripts</c>.</summary>
    internal static class MapScripts
    {
        /// <summary>
        /// Registers a map event; calling <see cref="IDisposable.Dispose"/> on the returned object removes it. Must be called on the main thread.
        /// Takes effect the next time the map's script is generated, i.e. the next map entry; a map already entered does not change, and after removal its commands in already generated scripts are ignored.
        /// </summary>
        /// <param name="mapKey">Map key.</param>
        /// <param name="trigger">Trigger.</param>
        /// <param name="lpKey">Marker key. Required for <see cref="MapEventTrigger.Check"/> and <see cref="MapEventTrigger.Stand"/>; <see cref="MapEventTrigger.Enter"/> takes no marker (pass null or an empty string).</param>
        /// <param name="handler">Event handler.</param>
        /// <exception cref="ArgumentException">The map key is empty, or the marker does not match the trigger.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="handler"/> is null.</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static IDisposable On(string mapKey, MapEventTrigger trigger, string? lpKey, Action<MapEventContext> handler)
            => On(mapKey, trigger, lpKey, handler, Assembly.GetCallingAssembly());

        /// <summary>When <see cref="MapAPI.Scripts.On"/> forwards here it passes the caller it obtained, so the owner is the mod rather than CradleLoader.</summary>
        internal static IDisposable On(string mapKey, MapEventTrigger trigger, string? lpKey, Action<MapEventContext> handler, Assembly caller)
        {
            string owner = Loader.ModulesAPI.ModNameOf(caller) ?? caller.GetName().Name;
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            string? normalizedLp = string.IsNullOrEmpty(lpKey) ? null : lpKey;
            string? error = MapScriptRegistry.Validate(mapKey, trigger, normalizedLp);
            if (error != null) throw new ArgumentException(error);

            MapEventBinding binding = MapScriptRegistry.Add(mapKey, trigger, normalizedLp, null, owner, handler);
            return new Subscription(binding);
        }

        /// <summary>All registered map events, including those from attribute scanning. Returns a snapshot; later registrations and removals do not affect it.</summary>
        public static IReadOnlyList<MapEventBinding> Bindings => MapScriptRegistry.Snapshot();

        sealed class Subscription : IDisposable
        {
            readonly MapEventBinding binding;
            bool disposed;

            internal Subscription(MapEventBinding binding) => this.binding = binding;

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                MapScriptRegistry.Remove(binding);
            }
        }
    }
}
