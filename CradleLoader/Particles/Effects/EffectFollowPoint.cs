using System;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// SETTER 时间线跟随一个原版对象（owner）时，取它身上的哪个点。每个值原样对应原版 <c>PTCThread.StFollow</c> 的一个代码，
    /// 实际坐标由 owner 的 <c>getEffectReposition</c> 给出，各类不同；下面写的是原版角色基类（<c>M2Attackable</c>）
    /// 和魔法对象（<c>MagicItem</c>）的取法。角色基类除 <see cref="None"/>、<see cref="Target"/>、<see cref="Head"/> 外都取自身绘制位置。
    /// </summary>
    public enum EffectFollowPoint
    {
        /// <summary>不跟随，对应 <c>StFollow.NO_FOLLOW</c>。</summary>
        None,
        /// <summary>
        /// 施法者，对应 <c>StFollow.FOLLOW_C</c>。
        /// </summary>
        Caster,
        /// <summary>
        /// 原版的"目标点"，对应 <c>StFollow.FOLLOW_T</c>，取 <c>getTargetPos()</c>：角色基类是身前 0.85 倍半宽处，玩家是法杖尖，敌人是自身中心；
        /// 魔法对象取施法者的 <c>getTargetPos()</c>（个别原版魔法改取它的 <c>sx</c>/<c>sy</c> 或 <c>dx</c>/<c>dy</c>）。
        /// </summary>
        Target,
        /// <summary>
        /// 臀部，对应 <c>StFollow.FOLLOW_HIP</c>。
        /// </summary>
        Hip,
        /// <summary>
        /// 头部，对应 <c>StFollow.FOLLOW_HEAD</c>。
        /// </summary>
        Head,
        /// <summary>
        /// 1.0.0 的旧名，名字有误导：取的是魔法当前所在的位置，不是施法起点。
        /// </summary>
        [Obsolete("Source follows the magic's current position, not where it was cast from. Use EffectFollowPoint.MagicPosition, which behaves identically.")]
        Source,
        /// <summary>
        /// 对应 <c>StFollow.FOLLOW_D</c>，名字沿用 1.0.0，并不代表目的地。
        /// </summary>
        Destination,
        /// <summary>
        /// 魔法阵位置，对应 <c>StFollow.FOLLOW_MAGICCIRCLE</c>。
        /// </summary>
        MagicCircle,
        /// <summary>
        /// 魔法当前所在的位置，对应 <c>StFollow.FOLLOW_S</c>（和旧名 <see cref="Source"/> 相同）。
        /// </summary>
        MagicPosition,
    }
}
