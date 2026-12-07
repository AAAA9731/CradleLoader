using System;

namespace CradleLoader.Particles.Effects
{
    /// <summary>一次单粒子生成请求：坐标、层、寿命与起播偏移。</summary>
    public sealed class ParticleSpawnRequest
    {
        private ParticleSpawnRequest(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>在地图坐标 (<paramref name="x"/>, <paramref name="y"/>)（格）生成单粒子的请求。</summary>
        public static ParticleSpawnRequest At(float x, float y, float z = 0f) => new ParticleSpawnRequest(x, y, z);

        /// <summary>生成位置的横坐标，地图坐标（格）。</summary>
        public float X { get; }
        /// <summary>生成位置的纵坐标，地图坐标（格）。</summary>
        public float Y { get; }
        /// <summary>附加参数，原样传给原版 <c>PtcN</c> 的 <c>_z</c>，含义由粒子模板决定，缺省 0。</summary>
        public float Z { get; }
        /// <summary>用 <see cref="WithLife"/> 指定的寿命帧数；<c>null</c> 时按模板的 <c>maxt</c>（向上取整，至少 1）。</summary>
        public int? LifeFrames { get; private set; }
        /// <summary>起播偏移，单位帧，原样传给原版 <c>PtcN</c> 的 <c>_saf</c>。</summary>
        public int StartOffsetFrames { get; private set; }
        /// <summary>生成所在的特效层，缺省 <see cref="EffectLayer.World"/>，用 <see cref="OnLayer"/> 改。</summary>
        public EffectLayer Layer { get; private set; } = EffectLayer.World;

        /// <summary>
        /// 显式覆盖寿命帧数（至少 1，否则抛 ArgumentOutOfRangeException）。只有模板声明了 <c>time maxt</c>（原版 rep_time）才会生效；
        /// 不设置时按模板的 <c>maxt</c> 播放。
        /// </summary>
        public ParticleSpawnRequest WithLife(int frames)
        {
            if (frames < 1)
                throw new ArgumentOutOfRangeException(nameof(frames));
            LifeFrames = frames;
            return this;
        }

        /// <summary>延迟 frames 帧起播（不能为负）。与 WithStartAge 共用起播偏移，后调用的覆盖前一个。</summary>
        public ParticleSpawnRequest WithDelay(int frames)
        {
            if (frames < 0)
                throw new ArgumentOutOfRangeException(nameof(frames));
            StartOffsetFrames = frames;
            return this;
        }

        /// <summary>起播时视为已经过去 frames 帧（不能为负）。与 WithDelay 共用起播偏移，后调用的覆盖前一个。</summary>
        public ParticleSpawnRequest WithStartAge(int frames)
        {
            if (frames < 0)
                throw new ArgumentOutOfRangeException(nameof(frames));
            StartOffsetFrames = -frames;
            return this;
        }

        /// <summary>指定生成在哪个特效层，缺省 <see cref="EffectLayer.World"/>；返回自身以便链式调用。</summary>
        public ParticleSpawnRequest OnLayer(EffectLayer layer)
        {
            Layer = layer;
            return this;
        }
    }
}
