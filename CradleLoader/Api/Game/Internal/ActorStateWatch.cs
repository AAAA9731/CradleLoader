using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using m2d;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// 玩家与敌人的状态机状态和生死，按对象做写入点括号：某个角色最外层的写入方法进入时记下 (状态, 是否存活)，
    /// 最外层退出时比对，变了就同步发布。同一个角色的写入方法互相嵌套（扣血里切状态）时只在最外层比一次。
    /// 不给角色留任何长期状态：括号外的角色在这里没有记录，对象池复用也不会留下过期基线。只在 Unity 主线程使用。
    /// </summary>
    internal static class ActorStateWatch
    {
        sealed class Bracket
        {
            internal int Depth;
            internal int State;
            internal bool Alive;
        }

        /// <summary>按引用比较：Unity 对象重载了相等，已销毁的对象与 null 相等，不能拿来当字典键的语义。</summary>
        sealed class ReferenceComparer : IEqualityComparer<M2Attackable>
        {
            public bool Equals(M2Attackable x, M2Attackable y) => ReferenceEquals(x, y);

            public int GetHashCode(M2Attackable obj) => RuntimeHelpers.GetHashCode(obj);
        }

        static readonly Dictionary<M2Attackable, Bracket> open = new(new ReferenceComparer());

        /// <summary>写入方法开始。只看玩家与敌人，其它角色没有对外的状态事件。</summary>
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

            // 没人订阅就不开括号：扣血、切状态都是高频路径。
            if (!HasSubscribers || !TryRead(actor, out int state, out bool alive))
            {
                return;
            }

            open.Add(actor, new Bracket { Depth = 1, State = state, Alive = alive });
        }

        /// <summary>写入方法结束（含抛异常退出）。最外层退出时比对并发布。</summary>
        internal static void Exit(object instance)
        {
            if (instance is not M2Attackable actor || !open.TryGetValue(actor, out Bracket bracket) || --bracket.Depth > 0)
            {
                return;
            }

            open.Remove(actor);

            // 新游戏/读档整体重建世界期间只是装载存档里的状态，不算一次变化。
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
