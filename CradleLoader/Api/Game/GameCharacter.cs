using System;
using m2d;

namespace CradleLoader.API
{
    /// <summary>
    /// 场上角色（玩家/敌人/NPC 共通部分）：位置、速度、朝向、体力与魔力，以及位移、治疗和伤害；
    /// 独有状态机分别在 <see cref="GamePlayer"/>、<see cref="GameEnemy"/>。
    /// 角色对象是对象池复用的，不要缓存原生对象；敌人等角色的包装器随地图切换整批失效，玩家的包装器跨图保留（见 <see cref="GamePlayer"/>）。
    /// </summary>
    public class GameCharacter : GameInstance<M2Attackable>, Drawing.IMapDrawTarget
    {
        // ── 事件（处理函数的 sender 是这个实例）────────────────────────────────

        internal GameCallbackChannel<KnockbackAppliedEventArgs> knockbackAppliedChannel;

        /// <summary>该角色实例被施加击退速度后触发。</summary>
        public event EventHandler<KnockbackAppliedEventArgs> KnockbackApplied
        {
            add => Subscribe(ref knockbackAppliedChannel, value, "GameCharacter.KnockbackApplied");
            remove => knockbackAppliedChannel?.Remove(value);
        }

        internal GameCallbackChannel<StatusChangedEventArgs> statusAddedChannel;

        /// <summary>该角色实例新增状态效果后触发。</summary>
        public event EventHandler<StatusChangedEventArgs> StatusAdded
        {
            add => Subscribe(ref statusAddedChannel, value, "GameCharacter.StatusAdded");
            remove => statusAddedChannel?.Remove(value);
        }

        internal GameCallbackChannel<StatusChangedEventArgs> statusRefreshedChannel;

        /// <summary>该角色实例已有状态效果被刷新后触发。</summary>
        public event EventHandler<StatusChangedEventArgs> StatusRefreshed
        {
            add => Subscribe(ref statusRefreshedChannel, value, "GameCharacter.StatusRefreshed");
            remove => statusRefreshedChannel?.Remove(value);
        }

        internal GameCallbackChannel<StatusChangedEventArgs> statusRemovedChannel;

        /// <summary>该角色实例的状态效果被移除后触发。</summary>
        public event EventHandler<StatusChangedEventArgs> StatusRemoved
        {
            add => Subscribe(ref statusRemovedChannel, value, "GameCharacter.StatusRemoved");
            remove => statusRemovedChannel?.Remove(value);
        }

        internal GameCallbackChannel<DamageAppliedEventArgs> damageAppliedChannel;

        /// <summary>该角色实例的一次多段伤害结算完成后触发。</summary>
        public event EventHandler<DamageAppliedEventArgs> DamageApplied
        {
            add => Subscribe(ref damageAppliedChannel, value, "GameCharacter.DamageApplied");
            remove => damageAppliedChannel?.Remove(value);
        }

        internal GameCallbackChannel<HpDamageAppliedEventArgs> hpDamageAppliedChannel;

        /// <summary>该角色实例实际损失体力值后触发。</summary>
        public event EventHandler<HpDamageAppliedEventArgs> HpDamageApplied
        {
            add => Subscribe(ref hpDamageAppliedChannel, value, "GameCharacter.HpDamageApplied");
            remove => hpDamageAppliedChannel?.Remove(value);
        }

        internal GameCallbackChannel<MpDamageAppliedEventArgs> mpDamageAppliedChannel;

        /// <summary>该角色实例实际损失魔力值后触发。</summary>
        public event EventHandler<MpDamageAppliedEventArgs> MpDamageApplied
        {
            add => Subscribe(ref mpDamageAppliedChannel, value, "GameCharacter.MpDamageApplied");
            remove => mpDamageAppliedChannel?.Remove(value);
        }

        internal GameCallbackChannel<RecoveryAppliedEventArgs> recoveryAppliedChannel;

        /// <summary>该角色实例实际恢复体力值或魔力值后触发。</summary>
        public event EventHandler<RecoveryAppliedEventArgs> RecoveryApplied
        {
            add => Subscribe(ref recoveryAppliedChannel, value, "GameCharacter.RecoveryApplied");
            remove => recoveryAppliedChannel?.Remove(value);
        }

        static readonly InstanceTable<M2Attackable, GameCharacter> Table = new();

        private protected GameCharacter(M2Attackable target) : base(target)
        {
        }

        /// <summary>取包装器的唯一入口。</summary>
        internal static GameCharacter Wrap(M2Attackable native)
        {
            if (native == null)
            {
                return null;
            }

            // 玩家/敌人优先返回更具体的子类包装器，省得下游再做一次类型判断。
            if (native is nel.PR pr)
            {
                return GamePlayer.Wrap(pr);
            }

            if (native is nel.NelEnemy enemy)
            {
                return GameEnemy.Wrap(enemy);
            }

            return Table.Get(native, static n => new GameCharacter(n));
        }

        /// <summary>只取已经建过的包装器，没建过返回 <c>null</c>（不新建）；给只在有订阅者时才值得干活的发布器用。</summary>
        internal static GameCharacter Peek(M2Attackable native)
        {
            if (native == null)
            {
                return null;
            }

            if (native is nel.PR pr)
            {
                return GamePlayer.Peek(pr);
            }

            if (native is nel.NelEnemy enemy)
            {
                return GameEnemy.Peek(enemy);
            }

            return Table.Peek(native);
        }

        internal static void InvalidateAll() => Table.InvalidateAll();

        internal static void SweepTable() => Table.Sweep();

        /// <summary>
        /// 换图后这个包装器是否仍然有效。默认为假：换了一代地图即整代作废，下次取要重新包装。
        /// 原生对象跨图仍是同一个的角色（玩家）覆写为真，此时只看原生对象还在不在。
        /// </summary>
        private protected virtual bool SurvivesMapChange => false;

        /// <summary>须用 Unity 的相等语义：对象被销毁后 == null 为真，但引用本身不为 null。</summary>
        private protected override bool IsNativeAlive
            => native != null && (SurvivesMapChange || GameRuntime.IsCurrentGeneration(this));

        private protected override string Describe() => $"{GetType().Name}({Key})";

        /// <summary>这个角色是在哪一代地图上取到的。地图一换，整代包装器作废（<see cref="SurvivesMapChange"/> 为真的除外）。</summary>
        internal int MapGeneration { get; } = GameMapLifecycle.Generation;

        // ── 查询 ────────────────────────

        /// <summary>该角色在地图上的名字，也就是 <see cref="GameMap.FindCharacter"/> 用的键。实例失效后仍可读。</summary>
        public string Key => native.key;

        /// <summary>该角色的横向坐标。</summary>
        public float X => Read(static t => t.x);

        /// <summary>该角色的纵向坐标。</summary>
        public float Y => Read(static t => t.y);

        /// <summary>该角色的横向速度。</summary>
        public float VelocityX => Read(static t => t.vx);

        /// <summary>该角色的纵向速度。</summary>
        public float VelocityY => Read(static t => t.vy);

        /// <summary>该角色碰撞矩形的宽度。</summary>
        public float Width => Read(static t => t.getSpWidth());

        /// <summary>该角色碰撞矩形的高度。</summary>
        public float Height => Read(static t => t.getSpHeight());

        /// <summary>该角色当前朝向。</summary>
        public GameFacing Facing => Read(static t => t.is_right ? GameFacing.Right : GameFacing.Left, GameFacing.Right);

        /// <summary>该角色当前体力值。</summary>
        public int Hp => (int)Read(static t => t.get_hp());

        /// <summary>该角色体力值上限。</summary>
        public int MaxHp => (int)Read(static t => t.get_maxhp());

        /// <summary>该角色当前魔力值。</summary>
        public int Mp => (int)Read(static t => t.get_mp());

        /// <summary>该角色魔力值上限。</summary>
        public int MaxMp => (int)Read(static t => t.get_maxmp());

        /// <summary>该角色当前是否存活。</summary>
        public bool IsAlive => Read(static t => t.is_alive);

        /// <summary>该角色当前是否处于指定姿态。</summary>
        public bool IsInPose(string pose) => Read(t => !string.IsNullOrEmpty(pose) && t.SpPoseIs(pose));

        // ── 动作 ──────────────────────────

        /// <summary>把该角色直接移动到目标坐标。硬设位置，不做寻路，也不做碰撞回退。</summary>
        public void Teleport(GameVector2 position) => Act(t => t.setTo(position.X, position.Y));

        /// <summary>按坐标偏移移动该角色，返回是否移动成功；<paramref name="checkFoot"/> 为真走带碰撞的位移，为假直接硬设位置。</summary>
        public bool MoveBy(GameVector2 delta, bool checkFoot = true)
        {
            if (!checkFoot)
            {
                return Act(t => t.setTo(t.x + delta.X, t.y + delta.Y));
            }

            return Act(t => t.moveWithFoot(delta.X, delta.Y, null, null, null, false, false));
        }

        /// <summary>设置该角色的移动速度，覆盖本帧自算速度，适合击退、弹射等效果。</summary>
        public void SetVelocity(GameVector2 velocity) => Act(t => t.setVelocityForce(velocity.X, velocity.Y));

        /// <summary>设置该角色的朝向；<paramref name="forceSprite"/> 为真时图像立即跟着翻转，否则走原本的过渡动画。</summary>
        public void SetFacing(GameFacing facing, bool forceSprite = false)
        {
            // 走游戏的 setAim 而非直接写 is_right，避免图像朝向与逻辑朝向脱节。
            XX.AIM aim = facing == GameFacing.Right ? XX.AIM.R : XX.AIM.L;
            Act(t => t.setAim(aim, forceSprite));
        }

        /// <summary>
        /// 切换该角色的精灵姿态，返回是否执行成功。
        /// 走游戏自己的 <c>SpSetPose</c>，不生成也不解析 MoveScript 文本。
        /// </summary>
        public bool SetPose(string pose) => Act(t =>
        {
            if (string.IsNullOrEmpty(pose))
            {
                return false;
            }

            t.SpSetPose(pose);
            return true;
        });

        /// <summary>
        /// 把该角色放到当前地图的具名锚点（标签点）上，返回是否成功；锚点不存在时返回 <c>false</c>。
        /// 这是瞬时定位，不是寻路移动。
        /// </summary>
        public bool MoveToAnchor(string anchorKey) => Act(t =>
        {
            if (string.IsNullOrEmpty(anchorKey) || t.Mp?.getLabelPoint(anchorKey) == null)
            {
                return false;
            }

            t.setToLabelPt(anchorKey);
            return true;
        });

        /// <summary>恢复该角色的体力值。实际回了多少由游戏的上限与溢出规则决定。</summary>
        public void HealHp(int amount) => Act(t =>
        {
            if (amount <= 0)
            {
                return;
            }

            float before = t.get_hp();
            t.cureHp(amount);
            PublishRecovery(this, (int)(t.get_hp() - before), 0);
        });

        /// <summary>恢复该角色的魔力值。</summary>
        public void HealMp(int amount) => Act(t =>
        {
            if (amount <= 0)
            {
                return;
            }

            float before = t.get_mp();
            t.cureMp(amount);
            PublishRecovery(this, 0, (int)(t.get_mp() - before));
        });

        /// <summary>对该角色造成体力值伤害，返回实际扣掉的数值（抗性/护盾/无敌帧会裁剪）；<paramref name="force"/> 无视这些判定。</summary>
        public int DamageHp(int amount, bool force = false)
            => Act(t => amount <= 0 ? 0 : t.applyHpDamage(amount, force, null));

        /// <summary>对该角色造成魔力值伤害，返回实际扣掉的数值。</summary>
        public int DamageMp(int amount, bool force = false)
            => Act(t => amount <= 0 ? 0 : t.applyMpDamage(amount, force, null));

        // ── Drawing 跟随协议 ────────────────────────────

        /// <summary>
        /// <see cref="Drawing.IMapDrawTarget"/> 的实现：让地图 Drawing Surface 跟着这个角色跑。
        /// 显式实现，不进入 <see cref="GameCharacter"/> 自己的公共表面；包装器已失效时返回 <c>false</c>，
        /// 由跟随方按 <see cref="Drawing.MapTargetLostBehavior"/> 决定怎么处理。
        /// </summary>
        bool Drawing.IMapDrawTarget.TryGetMapPosition(out Drawing.DrawPoint position)
        {
            if (!IsValid)
            {
                position = default;
                return false;
            }

            position = new Drawing.DrawPoint(native.x, native.y);
            return true;
        }

        internal static void PublishRecovery(GameCharacter character, int hp, int mp)
        {
            if (character == null || (hp == 0 && mp == 0))
            {
                return;
            }

            character.recoveryAppliedChannel?.Publish(character, () => new RecoveryAppliedEventArgs(character, hp, mp));
        }
    }
}
