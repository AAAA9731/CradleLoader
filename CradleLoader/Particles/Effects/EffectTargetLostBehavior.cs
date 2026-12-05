namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// 跟随的 <see cref="CradleLoader.Drawing.IMapDrawTarget"/> 返回 false（暂时不可用、已离开地图或已失效）后，对这条时间线的处理。
    /// 原版 SETTER 线程只有继续播和被 kill 两种状态，没有隐藏选项。
    /// </summary>
    public enum EffectTargetLostBehavior
    {
        /// <summary>
        /// 停掉时间线，已经派生的子粒子继续播完。对应原版 <c>PTCThread.kill(true)</c>。
        /// </summary>
        StopTimeline,

        /// <summary>
        /// 不重定位，时间线继续按脚本跑，子粒子停在最后跟到的位置。这是原版 listener 不给坐标时的处理（<c>PosEffectReposit.z = 0</c>）。
        /// </summary>
        Freeze,

        /// <summary>连 stock 子粒子一起清掉，画面上立刻消失。对应原版 <c>PTCThread.kill(false)</c>。</summary>
        StopAll,
    }
}
