using System;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 与具体实体无关的世界查询。日夜与危险度走 CradleLoader 的能力层——原版的日夜控制器
    /// 在标题画面/地图切换期可能还没建好，能力层已经处理过这些空窗。
    /// </summary>
    public sealed class MagicWorldServices
    {
        private readonly Random random;

        internal MagicWorldServices(int seed)
        {
            random = new Random(seed);
        }

        /// <summary>原版全局帧计数。</summary>
        public int FrameCount => XX.IN.totalframe;

        /// <summary>当前是否夜晚。</summary>
        public bool IsNight => CLAPI.Game.World.IsNight;

        /// <summary>当前危险度。</summary>
        public float DangerLevel => CLAPI.Game.World.DangerLevel;

        /// <summary>
        /// 每个施法实例独立的随机源，种子来自实例序号：并发施法各自独立，
        /// 也不会去动原版自己的随机状态（那会影响原版逻辑的可复现性）。
        /// </summary>
        public float NextFloat() => (float)random.NextDouble();

        public float NextFloat(float min, float max) => min + (float)random.NextDouble() * (max - min);

        public int NextInt(int minInclusive, int maxExclusive) => random.Next(minInclusive, maxExclusive);

        /// <summary>该矩形是否在摄像机内。用于"飞出画面就结束"这类判定。</summary>
        public bool IsInCamera(UnityEngine.Vector2 center, float width, float height, float marginPixels = 0f)
        {
            m2d.Map2d map = CLAPI.Game.World.CurrentMap;
            return map != null && map.isinCamera(center.x, center.y, width, height, marginPixels);
        }
    }
}
