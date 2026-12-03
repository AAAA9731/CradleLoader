using System;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// 玩家角色，共通能力继承自 <see cref="GameCharacter"/>，这里只放玩家独有的状态机。
    /// 玩家在换图后仍是同一个原生对象，所以包装器跨地图保留、回调不会因换图被清空；只有新游戏/读档时才整体作废。
    /// </summary>
    public sealed class GamePlayer : GameCharacter
    {
        // ── 事件（处理函数的 sender 是这个实例）────────────────────────────────

        internal GameCallbackChannel<PlayerStateChangedEventArgs> stateChangedChannel;

        /// <summary>该玩家实例的状态实际变化后触发。</summary>
        public event EventHandler<PlayerStateChangedEventArgs> StateChanged
        {
            add => Subscribe(ref stateChangedChannel, value, "GamePlayer.StateChanged");
            remove => stateChangedChannel?.Remove(value);
        }

        internal GameCallbackChannel<PlayerDiedEventArgs> diedChannel;

        /// <summary>该玩家实例首次进入死亡状态后触发。</summary>
        public event EventHandler<PlayerDiedEventArgs> Died
        {
            add => Subscribe(ref diedChannel, value, "GamePlayer.Died");
            remove => diedChannel?.Remove(value);
        }

        internal GameCallbackChannel<PlayerRevivedEventArgs> revivedChannel;

        /// <summary>该玩家实例从死亡状态恢复后触发。</summary>
        public event EventHandler<PlayerRevivedEventArgs> Revived
        {
            add => Subscribe(ref revivedChannel, value, "GamePlayer.Revived");
            remove => revivedChannel?.Remove(value);
        }

        static readonly InstanceTable<PR, GamePlayer> Table = new();

        GamePlayerState lastState;
        bool lastAlive;

        GamePlayer(PR target) : base(target)
        {
            lastState = StateOf(target);
            lastAlive = target.is_alive;
        }

        /// <summary>换图不作废玩家包装器（见类说明），失效只靠新游戏/读档的整体作废或原生对象被销毁。</summary>
        private protected override bool SurvivesMapChange => true;

        internal static GamePlayer Wrap(PR native) => Table.Get(native, static n => new GamePlayer(n));

        internal static GamePlayer Peek(PR native) => Table.Peek(native);

        internal static void InvalidateAllPlayers() => Table.InvalidateAll();

        internal static void SweepPlayers() => Table.Sweep();

        private protected override string Describe() => "GamePlayer";

        /// <summary>获取该玩家当前状态。游戏在新版本里加入的未知状态会原样以数值形式返回。</summary>
        public GamePlayerState State => Read(static t => StateOf((PR)t), GamePlayerState.Offline);

        /// <summary>判断该玩家是否正在咏唱魔法。</summary>
        public bool IsChanting => Read(static t => ((PR)t).magic_chanting);

        /// <summary>判断该玩家当前是否可以执行游戏动作（复用游戏自己的判定，演出/菜单/读档中均为 <c>false</c>）。</summary>
        public bool CanAct => Read(static _ => GameBinding.CurrentMap?.playerActionUseable() ?? false);

        /// <summary>切换该玩家到指定状态。<b>高权限</b>操作：会绕过前后摇、无敌帧、技能锁等正常状态迁移流程，慎用。</summary>
        public void ChangeState(GamePlayerState state) => Act(t => ((PR)t).changeState((PR.STATE)(int)state));

        /// <summary>判断该玩家是否处于普通状态（可自由行动，没有在受伤/演出/被吞/坐板凳）。</summary>
        public bool IsNormalState => Read(static t => ((PR)t).isNormalState());

        /// <summary>判断该玩家是否处于魔法相关状态。</summary>
        public bool IsMagicState => Read(static t => ((PR)t).isMagicState());

        static GamePlayerState StateOf(PR pr) => (GamePlayerState)(int)pr.state;

        /// <summary>
        /// 由补丁在原版改状态（<c>PR.changeState</c>）、扣血/回血/复活（<c>applyHpDamage</c>、<c>cureHp</c>、
        /// <c>recoverFromGameOver</c>、替身复活等）之后调用：与上次记下的比，变了就发状态变化/死亡/复活三条实例回调。
        /// 嵌套调用时内层先发，外层再比时已无变化，不会重复。
        /// </summary>
        internal void ObserveState(bool publish)
        {
            if (!IsValid)
            {
                return;
            }

            PR pr = (PR)native;
            GamePlayerState current = StateOf(pr);
            if (current != lastState)
            {
                GamePlayerState previous = lastState;
                lastState = current;
                if (publish)
                {
                    stateChangedChannel?.Publish(this, () => new PlayerStateChangedEventArgs(this, previous, current));
                }
            }

            bool alive = pr.is_alive;
            if (alive == lastAlive)
            {
                return;
            }

            lastAlive = alive;
            if (!publish)
            {
                return;
            }

            if (alive)
            {
                revivedChannel?.Publish(this, () => new PlayerRevivedEventArgs(this));
            }
            else
            {
                diedChannel?.Publish(this, () => new PlayerDiedEventArgs(this));
            }
        }
    }
}
