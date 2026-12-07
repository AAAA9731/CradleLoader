using nel;
using CradleLoader.Drawing;
using UnityEngine;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Wrapper of the vanilla <c>MagicItem</c>, i.e. the magic entity of this cast. Authors cannot reach <c>MagicItem</c>, <c>phase</c>, <c>t</c> or the holder;
    /// they are pooled mutable state. Every access first checks <see cref="IsAlive"/> (same object, same id, not killed); once the entity is gone,
    /// <see cref="Position"/> and <see cref="Velocity"/> only read and write the last known values, not the vanilla entity.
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

        /// <summary>Whether the vanilla entity is still the one from this cast. false once it has gone back to the pool, been reused by a newer cast, or been killed.</summary>
        public bool IsAlive => item != null && item.id == itemId && !item.killed;

        /// <summary>Map coordinates (tiles).</summary>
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

        /// <summary>Movement per frame (tiles/frame); <see cref="Integrate"/> advances by it.</summary>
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

        /// <summary>Cast direction. false when the entity is gone.</summary>
        public bool IsFacingRight => IsAlive && item.is_right;

        /// <summary>Aim point the game computed for this cast (map coordinates).</summary>
        public Vector2 AimPosition => IsAlive ? (Vector2)item.PosA : lastPosition;

        // -- Drawing follow protocol ----------------

        /// <summary>
        /// Lets map Drawing follow the vanilla entity. Explicit implementation, not part of the public surface; authors read coordinates from <see cref="Position"/>.
        /// Returns false once the entity is gone so the follower knows the target is gone; otherwise drawing would stay at the death position.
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

        /// <summary>Advances one Tick by <see cref="Velocity"/>; equivalent to <c>Position += Velocity * clock.DeltaFrames</c>. Does not move when clock is null.</summary>
        public void Integrate(MagicClock clock)
        {
            if (clock == null)
            {
                return;
            }

            Position = Position + Velocity * clock.DeltaFrames;
        }

        /// <summary>
        /// Runs an explosion check centered on <paramref name="at"/> (map coordinates) with radius <paramref name="radius"/> (tiles).
        /// <paramref name="hpDamage"/> and <paramref name="mpDamage"/> are the HP and MP damage of this attack.
        /// Hits only the side hostile to the caster: casts by the player (and player-side factions) hit enemies, casts by enemies and hostile factions hit the player side, casts by neutral factions hit nobody;
        /// each target is hit at most once per call, walls are ignored, and the caster itself is not hurt. Returns true when at least one target is hit.
        /// Returns false when the entity is gone, <paramref name="radius"/> is not greater than 0, or the ray, attack info or caster is missing.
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

            // hittype and pr_myself_fire are restored in finally; hpdmg0 and mpdmg0 are not, keeping the values passed in.
            m2d.HITTYPE savedHitType = ray.hittype;
            bool savedPrMyselfFire = atk.pr_myself_fire;
            try
            {
                // RadiusM takes map units. LenM(0) zeroes the ray length, leaving only a circle check.
                ray.PosMap(at.x, at.y).RadiusM(radius).LenM(0f);
                ray.clearReflectBuffer();

                // Clear the hit locks left by the previous explosion so each target is hit only once this time.
                ray.clearHittedTarget();

                // check_mv_hit enables both PR and EN, then keeps only the opposite side by the faction bits set at cast time (MagicItem.hittype):
                // player-side magic (MGHIT.PR) hits EN targets (enemies), enemy-side magic (MGHIT.EN) hits PR targets (the player), and with neither bit (neutral) nothing is hit.
                bool hitsEnemies = (item.hittype & nel.MGHIT.PR) != 0;
                bool hitsPlayers = (item.hittype & nel.MGHIT.EN) != 0;
                if (!hitsEnemies && !hitsPlayers)
                {
                    return false;
                }

                ray.check_mv_hit = true;
                ray.hittype &= ~(m2d.HITTYPE.WALL | m2d.HITTYPE.OTHER | m2d.HITTYPE.BERSERK_MYSELF);
                if (!hitsEnemies) ray.hittype &= ~m2d.HITTYPE.EN;
                if (!hitsPlayers) ray.hittype &= ~m2d.HITTYPE.PR;

                // With pr_myself_fire true, CircleCast adds back PR | BERSERK_MYSELF and the player gets hit, so turn it off first.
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
        /// Plays the vanilla sound <paramref name="cue"/> at the entity's position. Does nothing when the entity is gone or <paramref name="cue"/> is empty.
        /// </summary>
        public void PlaySound(string cue)
        {
            if (!IsAlive || string.IsNullOrEmpty(cue))
            {
                return;
            }

            // Keeps the vanilla default no_killable = true.
            item.playSndPos(cue, item.sx, item.sy);
        }
    }
}
