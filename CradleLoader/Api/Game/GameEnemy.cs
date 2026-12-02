using System;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// 场上的一个敌人。位置、体力、伤害这些共通能力继承自 <see cref="GameCharacter"/>，
    /// 这里只放敌人独有的种类编号、状态机与击退。
    /// </summary>
    public sealed class GameEnemy : GameCharacter
    {
        // ── 事件（处理函数的 sender 是这个实例）────────────────────────────────

        internal GameCallbackChannel<EnemyStateChangedCallbackData> stateChangedChannel;

        /// <summary>该敌人实例的状态实际变化后触发。</summary>
        public event EventHandler<EnemyStateChangedCallbackData> StateChanged
        {
            add => Subscribe(ref stateChangedChannel, value, "GameEnemy.StateChanged");
            remove => stateChangedChannel?.Remove(value);
        }

        internal GameCallbackChannel<EnemyDiedCallbackData> diedChannel;

        /// <summary>该敌人实例首次进入死亡状态后触发。</summary>
        public event EventHandler<EnemyDiedCallbackData> Died
        {
            add => Subscribe(ref diedChannel, value, "GameEnemy.Died");
            remove => diedChannel?.Remove(value);
        }

        /// <summary><c>ENEMYID</c> 最高位标记"狂暴形态"，非独立敌人种类，读编号时需先剥掉。</summary>
        const long OverdriveFlag = (long)ENEMYID._OVERDRIVE_FLAG;

        static readonly InstanceTable<NelEnemy, GameEnemy> Table = new();

        GameEnemyState lastState;
        bool lastAlive = true;

        GameEnemy(NelEnemy target) : base(target)
        {
            lastState = ReadState(target);
            lastAlive = ReadAlive(target);
        }

        internal static GameEnemy Wrap(NelEnemy native) => Table.Get(native, static n => new GameEnemy(n));

        internal static GameEnemy Peek(NelEnemy native) => Table.Peek(native);

        internal static void InvalidateAllEnemies() => Table.InvalidateAll();

        internal static void SweepEnemies() => Table.Sweep();

        NelEnemy Enemy => Native as NelEnemy;

        private protected override string Describe() => $"GameEnemy({EnemyId})";

        /// <summary>获取该敌人的种类编号。狂暴形态不体现在这里，看 <see cref="State"/>。</summary>
        public GameEnemyId EnemyId
            => Read(Enemy, static e => (GameEnemyId)(long)((long)e.id & ~OverdriveFlag), default);

        /// <summary>获取该敌人当前状态。</summary>
        public GameEnemyState State => ReadState(Enemy);

        /// <summary>切换该敌人到目标状态；绕过正常迁移条件，与 <see cref="GamePlayer.ChangeState"/> 一样是高权限动作。</summary>
        public void ChangeState(GameEnemyState state)
        {
            EnsureUsable();

            NelEnemy e = Enemy;
            if (e == null)
            {
                return;
            }

            try
            {
                e.changeState((NelEnemy.STATE)(int)state);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "GameEnemy.ChangeState");
            }
        }

        /// <summary>
        /// 对该敌人造成一次伤害，返回实际扣掉的体力值；魔力伤害同样结算但不在返回值中，
        /// 需要请订阅 <see cref="GameCharacter.MpDamageApplied"/>。
        /// </summary>
        public int ApplyDamage(EnemyDamageRequest request)
        {
            EnsureUsable();

            int hp = request.HpDamage > 0 ? DamageHp(request.HpDamage, request.Force) : 0;
            if (request.MpDamage > 0)
            {
                DamageMp(request.MpDamage, request.Force);
            }

            return hp;
        }

        /// <summary>给该敌人追加击退速度，走游戏自身击退通道，因此仍受其抗击退判定影响。</summary>
        public void AddKnockback(KnockbackRequest request)
        {
            EnsureUsable();

            NelEnemy e = Enemy;
            if (e == null)
            {
                return;
            }

            if (request.Velocity == 0f)
            {
                return;
            }

            try
            {
                // 方向就是 v0 的正负，原版不读朝向，这里也不碰 is_right。
                e.addKnockbackVelocity(request.Velocity, null, null, default);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "GameEnemy.AddKnockback");
            }
        }

        /// <summary>也供构造函数调用，那时 <see cref="GameInstance.IsValid"/> 还没法用，故直接收原生对象。</summary>
        static TValue Read<TValue>(NelEnemy e, Func<NelEnemy, TValue> read, TValue fallback)
        {
            if (e == null)
            {
                return fallback;
            }

            try
            {
                return read(e);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        static GameEnemyState ReadState(NelEnemy e)
            => Read(e, static x => (GameEnemyState)(int)x.state, GameEnemyState.Stand);

        static bool ReadAlive(NelEnemy e) => Read(e, static x => x.is_alive, false);

        /// <summary>
        /// 由补丁在原版改状态（<c>changeState</c>/<c>changeStateToDie</c>/<c>prepareVanish</c>）、扣血回血、
        /// 死亡收尾与销毁之后调用：与上次记下的比，变了就发状态变化/死亡两条实例回调。
        /// </summary>
        internal void ObserveState(bool publish)
        {
            NelEnemy e = Enemy;
            if (e == null)
            {
                return;
            }

            GameEnemyState current = ReadState(e);
            if (current != lastState)
            {
                GameEnemyState previous = lastState;
                lastState = current;
                if (publish)
                {
                    stateChangedChannel?.Publish(this, () => new EnemyStateChangedCallbackData(this, previous, current));
                }
            }

            bool alive = ReadAlive(e);
            if (alive == lastAlive)
            {
                return;
            }

            lastAlive = alive;
            if (publish && !alive)
            {
                diedChannel?.Publish(this, () => new EnemyDiedCallbackData(this));
            }
        }
    }
}
