using System;
using m2d;

namespace CradleLoader.API
{
    /// <summary>
    /// Map lifecycle: called by map patches at the moment the game actually opens/closes a map or initializes/closes map actions, publishing the matching events synchronously on the spot
    /// instead of comparing the current map every frame. The game changes the current map in two steps (<c>curMap</c> first becomes <c>null</c> when the old map closes, then points to the new map when it opens),
    /// so <c>MapChanged</c> is faithfully published twice.
    /// </summary>
    internal static class GameMapLifecycle
    {
        /// <summary>
        /// Called synchronously the moment the current map changes, with (old current map, new current map); either side may be <c>null</c>.
        /// Lets CradleLoader's own subsystems (Drawing's map Surfaces etc.) catch up before the public <c>MapChanged</c>.
        /// </summary>
        internal static event Action<Map2d, Map2d> CurrentMapChanged;

        static Map2d current;

        /// <summary>Whether this map is the game's current map right now.</summary>
        internal static bool IsCurrent(Map2d map) => map != null && ReferenceEquals(map.M2D?.curMap, map);

        /// <summary><c>Map2d.open</c> finished opening in NORMAL mode: this map became the current map.</summary>
        internal static void Opened(Map2d map)
        {
            if (IsCurrent(map))
            {
                SetCurrent(map);
            }
        }

        /// <summary><c>Map2d.close()</c> finished: publishes <c>MapClosed</c>; when the current map was closed, the current map becomes <c>null</c>.</summary>
        internal static void Closed(Map2d map, bool wasCurrent)
        {
            GameCallbackChannels.MapClosed.Publish(() => new MapEventArgs(map));
            StagedBattleRuntime.MapClosed(map);

            if (wasCurrent && !IsCurrent(map))
            {
                SetCurrent(null);
            }
        }

        /// <summary><c>NelM2DBase.mapActionInitted</c>: the current map's action logic finished initializing (once after opening, and again after the texture atlas is rebuilt).</summary>
        internal static void ActionInitialized(Map2d map)
            => GameCallbackChannels.MapActionInitialized.Publish(() => new MapEventArgs(map));

        /// <summary><c>NelM2DBase.mapActionClosed</c>: the current map's action logic closed (on map close and on texture atlas rebuild).</summary>
        internal static void ActionClosed(Map2d map)
            => GameCallbackChannels.MapActionClosed.Publish(() => new MapEventArgs(map));

        static void SetCurrent(Map2d next)
        {
            Map2d previous = current;
            if (ReferenceEquals(previous, next))
            {
                return;
            }

            current = next;
            GameSessionRuntime.ResetPlayerMapReady();
            NotifyCurrentMapChanged(previous, next);
            GameCallbackChannels.MapChanged.Publish(() => new MapChangedEventArgs(previous, next));
        }

        static void NotifyCurrentMapChanged(Map2d previous, Map2d next)
        {
            Action<Map2d, Map2d> handlers = CurrentMapChanged;
            if (handlers == null)
            {
                return;
            }

            // Call each in turn: one subsystem throwing should not keep later ones from following the map change.
            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<Map2d, Map2d>)handler)(previous, next);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "CurrentMapChanged hook");
                }
            }
        }
    }
}
