using System;
using nel;
using CradleLoader.API;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        public static partial class Game
        {
            /// <summary>
            /// Fights at battle points: the game's summoner areas (<c>M2LpSummon</c>), whose opening plays the fight's flash and brings up its border and battle music.
            /// A point can be staged: its fight looks and sounds the same, but spawns nothing and never ends by itself, so the mod decides who fights and ends it with <see cref="Close"/>.
            /// Only one fight runs at a time, as in the game.
            /// </summary>
            public static class Battles
            {
                /// <summary>The battle point whose fight is running; <c>null</c> when none is running.</summary>
                public static M2LpSummon Current => EnemySummoner.ActiveScript?.getSummonedArea();

                /// <summary>Whether the point is staged. False for <c>null</c>.</summary>
                public static bool IsStaged(M2LpSummon point) => StagedBattleRuntime.IsStaged(point);

                /// <summary>Whether the summoner runs the fight of a staged point. For patches that must leave a staged fight alone. False for <c>null</c>.</summary>
                public static bool IsStaged(EnemySummoner summoner) => summoner != null && StagedBattleRuntime.IsStaged(summoner.getSummonedArea());

                /// <summary>
                /// Stages the point or takes the mark off. A fight opened at a staged point spawns nothing and never ends by itself, whoever opens it (<see cref="Open"/>, the game, or another mod);
                /// end it with <see cref="Close"/>. Set the mark before the fight opens. The mark lasts until the point's map closes.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="point"/> is <c>null</c>.</exception>
                public static void SetStaged(M2LpSummon point, bool staged = true)
                {
                    if (point == null) throw new ArgumentNullException(nameof(point));
                    StagedBattleRuntime.Set(point, staged);
                }

                /// <summary>Whether a won fight at the point ends without the game's victory. False for <c>null</c>.</summary>
                public static bool IsQuietVictory(M2LpSummon point) => StagedBattleRuntime.IsQuiet(point);

                /// <summary>
                /// Marks the point so a fight won there ends like <see cref="Close"/>: no victory flash, no victory event, nothing rewarded, the point not marked cleared.
                /// <see cref="Callbacks.BattleWon"/> still fires, so the mod can act on the win itself. Can be set or taken off while the fight runs. The mark lasts until the point's map closes.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="point"/> is <c>null</c>.</exception>
                public static void SetQuietVictory(M2LpSummon point, bool quiet = true)
                {
                    if (point == null) throw new ArgumentNullException(nameof(point));
                    StagedBattleRuntime.SetQuiet(point, quiet);
                }

                /// <summary>
                /// Opens the point's fight the way the game does when the player starts it: the opening flash, the border and the battle music.
                /// The flash plays even when the map marks the point as silent. With <paramref name="spawnEnemies"/> false the point is staged first (see <see cref="SetStaged"/>);
                /// with true its mark is left as it is.
                /// Returns false when a fight is already running, outside the game world, or when the game does not open the point (for example its summoner script is missing).
                /// Harmony prefixes on <c>M2LpSummon.openSummoner</c> also apply here.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="point"/> is <c>null</c>.</exception>
                public static bool Open(M2LpSummon point, bool spawnEnemies = true)
                {
                    if (point == null) throw new ArgumentNullException(nameof(point));
                    if (!GameSessionRuntime.IsWorldActive || EnemySummoner.ActiveScript != null || point.Reader == null) return false;
                    if (!spawnEnemies) StagedBattleRuntime.Set(point, true);
                    point.type_no_effect = false;
                    // Without a mover the game skips its "is the player inside" check.
                    point.openSummoner(null);
                    return point.Reader.isActive();
                }

                /// <summary>
                /// Ends the running fight without a victory: the border comes down, the map's music returns and the enemies of the fight are removed.
                /// Nothing is rewarded and the point is not marked cleared. Returns false when no fight is running.
                /// </summary>
                public static bool Close()
                {
                    EnemySummoner summoner = EnemySummoner.ActiveScript;
                    if (summoner == null) return false;
                    summoner.close(clear_enemy: true, defeated: false);
                    return true;
                }
            }
        }
    }
}
