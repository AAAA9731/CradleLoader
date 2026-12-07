using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using m2d;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// State machine state and alive/dead status of the player and enemies, bracketed per object around writes: when an actor's outermost write method enters, (state, alive) is recorded;
    /// when the outermost one exits it is compared and published synchronously if changed. When an actor's write methods nest (state change inside HP damage), comparison happens only at the outermost.
    /// Keeps no long-lived state per actor: actors outside a bracket have no record here, so object pool reuse leaves no stale baseline. Unity main thread only.
    /// </summary>
    internal static class ActorStateWatch
    {
        sealed class Bracket
        {
            internal int Depth;
            internal int State;
            internal bool Alive;
        }

        /// <summary>Compares by reference: Unity objects overload equality, and a destroyed object equals null, which is unusable as dictionary key semantics.</summary>
        sealed class ReferenceComparer : IEqualityComparer<M2Attackable>
        {
            public bool Equals(M2Attackable x, M2Attackable y) => ReferenceEquals(x, y);

            public int GetHashCode(M2Attackable obj) => RuntimeHelpers.GetHashCode(obj);
        }

        static readonly Dictionary<M2Attackable, Bracket> open = new(new ReferenceComparer());

        /// <summary>A write method starts. Only the player and enemies are watched; other actors have no public state events.</summary>
        internal static void Enter(object instance)
        {
            if (instance is not M2Attackable actor || !(actor is PR || actor is NelEnemy))
            {
                return;
            }

            if (open.TryGetValue(actor, out Bracket bracket))
            {
                bracket.Depth++;
                return;
            }

            // No bracket when nobody subscribes: HP damage and state changes are hot paths.
            if (!HasSubscribers || !TryRead(actor, out int state, out bool alive))
            {
                return;
            }

            open.Add(actor, new Bracket { Depth = 1, State = state, Alive = alive });
        }

        /// <summary>A write method ends (including exit by exception). Compares and publishes on the outermost exit.</summary>
        internal static void Exit(object instance)
        {
            if (instance is not M2Attackable actor || !open.TryGetValue(actor, out Bracket bracket) || --bracket.Depth > 0)
            {
                return;
            }

            open.Remove(actor);

            // While a new game/load rebuilds the whole world, states are just loaded from the save; that is not a change.
            if (GameStateWatch.Rebuilding || !TryRead(actor, out int state, out bool alive))
            {
                return;
            }

            try
            {
                switch (actor)
                {
                    case PR player:
                        PublishPlayer(player, bracket, state, alive);
                        break;
                    case NelEnemy enemy:
                        PublishEnemy(enemy, bracket, state, alive);
                        break;
                }
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "Actor state changed");
            }
        }

        static bool HasSubscribers
            => GameCallbackChannels.PlayerStateChanged.HasSubscribers
               || GameCallbackChannels.PlayerDied.HasSubscribers
               || GameCallbackChannels.PlayerRevived.HasSubscribers
               || GameCallbackChannels.EnemyStateChanged.HasSubscribers
               || GameCallbackChannels.EnemyDied.HasSubscribers;

        static void PublishPlayer(PR player, Bracket before, int state, bool alive)
        {
            if (state != before.State)
            {
                var previous = (PR.STATE)before.State;
                var current = (PR.STATE)state;
                GameCallbackChannels.PlayerStateChanged.Publish(() => new PlayerStateChangedEventArgs(player, previous, current));
            }

            if (alive != before.Alive)
            {
                (alive ? GameCallbackChannels.PlayerRevived : GameCallbackChannels.PlayerDied)
                    .Publish(() => new PlayerEventArgs(player));
            }
        }

        static void PublishEnemy(NelEnemy enemy, Bracket before, int state, bool alive)
        {
            if (state != before.State)
            {
                var previous = (NelEnemy.STATE)before.State;
                var current = (NelEnemy.STATE)state;
                GameCallbackChannels.EnemyStateChanged.Publish(() => new EnemyStateChangedEventArgs(enemy, previous, current));
            }

            if (before.Alive && !alive)
            {
                GameCallbackChannels.EnemyDied.Publish(() => new EnemyDiedEventArgs(enemy));
            }
        }

        static bool TryRead(M2Attackable actor, out int state, out bool alive)
        {
            try
            {
                state = actor switch
                {
                    PR player => (int)player.state,
                    NelEnemy enemy => (int)enemy.state,
                    _ => 0,
                };
                alive = actor.is_alive;
                return true;
            }
            catch (Exception)
            {
                state = 0;
                alive = false;
                return false;
            }
        }
    }
}
