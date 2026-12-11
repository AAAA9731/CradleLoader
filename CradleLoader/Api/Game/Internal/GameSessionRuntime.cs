using System;
using System.Collections.Generic;
using m2d;

namespace CradleLoader.API
{
    /// <summary>
    /// Session-level services of the game layer: asset readiness gating, world start/end, and the per-frame pump driven by <see cref="Plugin"/>.
    /// </summary>
    internal static class GameSessionRuntime
    {
        static readonly List<Action> pendingReady = new(4);

        static bool readyAnnounced;

        /// <summary>Whether a world has started and not yet ended; keeps <c>WorldStarted</c>/<c>WorldEnded</c> paired.</summary>
        static bool worldActive;
        static Map2d readyMap;

        /// <summary>
        /// Whether game assets are fully ready; touching <c>MTRX.OMI</c>/<c>OMeshImages</c> before that throws NullReferenceException.
        /// Reads the <c>MTRX.loaded</c> field, not <c>MTRX.prepared</c>: that getter has side effects and advances the loading stage.
        /// </summary>
        internal static bool IsReady
        {
            get
            {
                try
                {
                    // Fully ready only when MTRX.loaded equals 7: icons, shaders, private initialization and audio sheets are all done.
                    return XX.MTRX.loaded == 7;
                }
                catch (Exception ex)
                {
                    // If touching game internals very early throws, treat it as "not ready yet" so the whole initialization chain is not brought down.
                    Plugin.Logger.LogWarning(
                        $"[CradleLoader] Exception while probing asset readiness; treating it as not ready: {ex.Message}");
                    return false;
                }
            }
        }

        /// <summary>Whether a world has started and not yet ended (after a new game or load, before returning to title).</summary>
        internal static bool IsWorldActive => worldActive;

        /// <summary>Registers a callback to run once ready; runs it immediately if already ready, otherwise queues it to run when assets become ready.</summary>
        internal static void WhenReady(Action action)
        {
            // While the batch queued at readiness has not finished running, new ones queue behind them to keep registration order.
            if (IsReady && pendingReady.Count == 0)
            {
                action();
                return;
            }

            pendingReady.Add(action);
        }

        /// <summary>
        /// Called by the <c>MTRX.prepared</c> patch at the moment asset loading reaches the last step (<c>MTRX.loaded</c> becomes 7); only the first call counts.
        /// Queued "run once ready" callbacks go into the callback queue instead of running inside the vanilla loading call stack.
        /// </summary>
        internal static void OnAssetsReady()
        {
            if (readyAnnounced)
            {
                return;
            }

            readyAnnounced = true;
            Plugin.Logger.LogMessage(
                $"[CradleLoader] Game assets became ready at frame {UnityEngine.Time.frameCount}.");
            Infra.CallbackRuntime.Enqueue(DrainReady);
        }

        /// <summary>Called every frame by <see cref="Plugin.Update"/>: reclaims finished sounds and dispatches queued internal callbacks.</summary>
        internal static void Pump()
        {
            GameAudioRuntime.Pump();
            Infra.CallbackRuntime.Drain();
        }

        /// <summary>Called every frame by <see cref="Plugin.LateUpdate"/>: catches anything queued after Update and before LateUpdate.</summary>
        internal static void PumpLate()
        {
            Infra.CallbackRuntime.Drain();
            if (!worldActive) return;
            WeatherOverrideRuntime.Pump();
            var game = GameBinding.NelM2D;
            Map2d map = game?.curMap;
            bool ready = map != null && !game.transferring_game_stopping
                && map.point_prepared && !map.need_init_action && !map.need_reentry_flag
                && GameBinding.Player is { destructed: false } player && ReferenceEquals(player.Mp, map);
            if (ready && !ReferenceEquals(readyMap, map))
            {
                readyMap = map;
                GameCallbackChannels.PlayerMapReady.Publish(() => new MapEventArgs(map));
            }
            TemporaryWorldRuntime.Pump(game, ready && ReferenceEquals(game.curMap, map) && !game.transferring_game_stopping);
        }

        internal static void ResetPlayerMapReady() => readyMap = null;

        /// <summary>The world (new game or load) has been built.</summary>
        internal static void WorldStarted(bool fromSave)
        {
            worldActive = true;
            TemporaryWorldRuntime.WorldStarted(fromSave);
            Plugin.Logger.LogMessage($"[CradleLoader] World started ({(fromSave ? "from save" : "new game")}).");
            GameCallbackChannels.WorldStarted.Publish(() => new WorldStartedEventArgs(fromSave));
        }

        /// <summary>The world is about to unload (back to title, or dropping the current world before an in-game load); not published for a world that never started.</summary>
        internal static void WorldEnding()
        {
            if (!worldActive)
            {
                return;
            }

            worldActive = false;
            GameCallbackChannels.WorldEnded.Publish(() => new WorldEndedEventArgs());
            ResetPlayerMapReady();
            TemporaryWorldRuntime.End();
            StagedBattleRuntime.End();
            CLAPI.Errors.Guard(WeatherOverrideRuntime.EndWorld, "releasing weather overrides at world end");
            GameAudioRuntime.ReleaseAll();
        }

        static void DrainReady()
        {
            if (pendingReady.Count == 0)
            {
                return;
            }

            // Copy first, then clear: items added by WhenReady calls inside callbacks must not be wiped by this round's Clear.
            var toRun = new List<Action>(pendingReady);
            pendingReady.Clear();

            foreach (Action action in toRun)
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "WhenReady callback");
                }
            }
        }
    }
}
