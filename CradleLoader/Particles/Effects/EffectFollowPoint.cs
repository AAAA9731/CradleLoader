using System;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// Which point on a vanilla object (owner) a SETTER timeline follows. Each value maps directly to one code of the game's <c>PTCThread.StFollow</c>;
    /// the actual position comes from the owner's <c>getEffectReposition</c> and differs per class. Below is how the game's character base class (<c>M2Attackable</c>)
    /// and magic objects (<c>MagicItem</c>) compute it. The character base class uses its own draw position for everything except <see cref="None"/>, <see cref="Target"/> and <see cref="Head"/>.
    /// </summary>
    public enum EffectFollowPoint
    {
        /// <summary>No following; <c>StFollow.NO_FOLLOW</c>.</summary>
        None,
        /// <summary>
        /// The caster; <c>StFollow.FOLLOW_C</c>.
        /// </summary>
        Caster,
        /// <summary>
        /// The game's "target point", <c>StFollow.FOLLOW_T</c>, from <c>getTargetPos()</c>: for the character base class it is 0.85 half-widths in front, for the player the staff tip, for enemies their center;
        /// magic objects use the caster's <c>getTargetPos()</c> (some vanilla magic uses its <c>sx</c>/<c>sy</c> or <c>dx</c>/<c>dy</c> instead).
        /// </summary>
        Target,
        /// <summary>
        /// Hip; <c>StFollow.FOLLOW_HIP</c>.
        /// </summary>
        Hip,
        /// <summary>
        /// Head; <c>StFollow.FOLLOW_HEAD</c>.
        /// </summary>
        Head,
        /// <summary>
        /// Old name from 1.0.0, misleading: it is the magic's current position, not the cast origin.
        /// </summary>
        [Obsolete("Source follows the magic's current position, not where it was cast from. Use EffectFollowPoint.MagicPosition, which behaves identically.")]
        Source,
        /// <summary>
        /// <c>StFollow.FOLLOW_D</c>; the name is kept from 1.0.0 and does not mean destination.
        /// </summary>
        Destination,
        /// <summary>
        /// Magic circle position; <c>StFollow.FOLLOW_MAGICCIRCLE</c>.
        /// </summary>
        MagicCircle,
        /// <summary>
        /// The magic's current position; <c>StFollow.FOLLOW_S</c> (same as the old name <see cref="Source"/>).
        /// </summary>
        MagicPosition,
    }
}
