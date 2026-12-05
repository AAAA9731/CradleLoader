namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 一次施法的时钟，单位是原版的帧（<c>fcnt</c>），不是秒。原版的数值按帧定义。
    /// 每个 Tick 推进一次，Tick 内读到的值不变。
    /// </summary>
    public sealed class MagicClock
    {
        /// <summary>本 Tick 的帧增量。原版正常速度下是 1，时停/慢放时更小。</summary>
        public float DeltaFrames { get; private set; }

        /// <summary>Task 开始以来累计的帧数。</summary>
        public float ElapsedFrames { get; private set; }

        /// <summary>Task 开始以来推进过的 Tick 次数。</summary>
        public int Ticks { get; private set; }

        internal void Advance(float deltaFrames)
        {
            DeltaFrames = deltaFrames;
            ElapsedFrames += deltaFrames;
            Ticks++;
        }
    }
}
