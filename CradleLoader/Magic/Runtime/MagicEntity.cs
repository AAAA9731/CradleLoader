using nel;
using CradleLoader.Drawing;
using UnityEngine;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 原版 <c>MagicItem</c> 的包装，即本次施法的魔法实体。作者拿不到 <c>MagicItem</c>、<c>phase</c>、<c>t</c> 或 holder，
    /// 它们是池化的可变状态。每次访问先检查 <see cref="IsAlive"/>（同一对象、id 未变、未被 kill）；实体失效后，
    /// <see cref="Position"/> 和 <see cref="Velocity"/> 只读写最后已知值，不写回原版实体。
    /// </summary>
    public sealed class MagicEntity : IMapDrawTarget
    {
        private readonly MagicItem item;
        private readonly int itemId;

        private Vector2 lastPosition;
        private Vector2 lastVelocity;

        internal MagicEntity(MagicItem item)
        {
            this.item = item;
            itemId = item.id;
            lastPosition = new Vector2(item.sx, item.sy);
            lastVelocity = new Vector2(item.dx, item.dy);
        }

        /// <summary>原版实体是否仍是本次施法的那一个。回池、被新一代施法复用或已 kill 后为 false。</summary>
        public bool IsAlive => item != null && item.id == itemId && !item.killed;

        /// <summary>地图坐标（格）。</summary>
        public Vector2 Position
        {
            get
            {
                if (IsAlive)
                {
                    lastPosition = new Vector2(item.sx, item.sy);
                }

                return lastPosition;
            }
            set
            {
                lastPosition = value;
                if (IsAlive)
                {
                    item.sx = value.x;
                    item.sy = value.y;
                }
            }
        }

        /// <summary>每帧位移（格/帧），<see cref="Integrate"/> 按它推进。</summary>
        public Vector2 Velocity
        {
            get
            {
                if (IsAlive)
                {
                    lastVelocity = new Vector2(item.dx, item.dy);
                }

                return lastVelocity;
            }
            set
            {
                lastVelocity = value;
                if (IsAlive)
                {
                    item.dx = value.x;
                    item.dy = value.y;
                }
            }
        }

        /// <summary>施法朝向。实体失效时为 false。</summary>
        public bool IsFacingRight => IsAlive && item.is_right;

        /// <summary>原版为这次施法算出的瞄准点（地图坐标）。</summary>
        public Vector2 AimPosition => IsAlive ? (Vector2)item.PosA : lastPosition;

        // ── Drawing 跟随协议 ────────────────

        /// <summary>
        /// 供地图 Drawing 跟随原版实体。显式实现，不进入公共表面，作者读坐标用 <see cref="Position"/>。
        /// 实体失效时返回 false，让跟随方知道目标没了；否则绘制会停在死亡位置。
        /// </summary>
        bool IMapDrawTarget.TryGetMapPosition(out DrawPoint position)
        {
            if (!IsAlive)
            {
                position = default;
                return false;
            }

            position = new DrawPoint(item.sx, item.sy);
            return true;
        }

        /// <summary>按 <see cref="Velocity"/> 推进一个 Tick，等价于 <c>Position += Velocity * clock.DeltaFrames</c>。clock 为 null 时不动。</summary>
        public void Integrate(MagicClock clock)
        {
            if (clock == null)
            {
                return;
            }

            Position = Position + Velocity * clock.DeltaFrames;
        }

        /// <summary>
        /// 以 <paramref name="at"/>（地图坐标）为圆心、<paramref name="radius"/>（格）为半径做爆炸判定。
        /// <paramref name="hpDamage"/>、<paramref name="mpDamage"/> 作为本次攻击的 HP、MP 伤害。
        /// 每次调用每个敌人最多命中一次，只命中敌人，不伤玩家、不碰墙。命中至少一个敌人时返回 true。
        /// 实体失效、<paramref name="radius"/> 不大于 0，或射线、攻击信息、施法者为空时返回 false。
        /// </summary>
        public bool Explode(Vector2 at, float radius, int hpDamage, int mpDamage = 0)
        {
            if (!IsAlive || !(radius > 0f))
            {
                return false;
            }

            m2d.M2Ray ray = item.Ray;
            nel.NelAttackInfo atk = item.Atk0;
            if (ray == null || atk == null || item.Caster == null)
            {
                return false;
            }

            // hittype 和 pr_myself_fire 在 finally 里还原；hpdmg0、mpdmg0 不还原，保留本次传入的值。
            m2d.HITTYPE savedHitType = ray.hittype;
            bool savedPrMyselfFire = atk.pr_myself_fire;
            try
            {
                // RadiusM 的参数是地图单位。LenM(0) 把射线长度归零，只做圆形判定。
                ray.PosMap(at.x, at.y).RadiusM(radius).LenM(0f);
                ray.clearReflectBuffer();

                // 清掉上一次爆炸留下的命中锁，本次每个目标只命中一次。
                ray.clearHittedTarget();

                // check_mv_hit 会同时打开 PR 与 EN，这里去掉 PR、墙与 OTHER，只留敌人。
                ray.check_mv_hit = true;
                ray.hittype &= ~(m2d.HITTYPE.PR | m2d.HITTYPE.WALL | m2d.HITTYPE.OTHER | m2d.HITTYPE.BERSERK_MYSELF);

                // pr_myself_fire 为真时 CircleCast 会加回 PR | BERSERK_MYSELF，玩家会被命中，所以先关掉。
                atk.pr_myself_fire = false;
                atk.hpdmg0 = hpDamage;
                atk.mpdmg0 = mpDamage;

                return item.MGC.CircleCast(item, ray, atk) != m2d.HITTYPE.NONE;
            }
            finally
            {
                ray.hittype = savedHitType;
                atk.pr_myself_fire = savedPrMyselfFire;
            }
        }

        /// <summary>
        /// 在实体位置播放原版音效 <paramref name="cue"/>。实体失效或 <paramref name="cue"/> 为空时不做任何事。
        /// </summary>
        public void PlaySound(string cue)
        {
            if (!IsAlive || string.IsNullOrEmpty(cue))
            {
                return;
            }

            // 沿用原版默认的 no_killable = true。
            item.playSndPos(cue, item.sx, item.sy);
        }
    }
}
