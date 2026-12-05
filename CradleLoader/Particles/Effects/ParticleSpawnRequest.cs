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

        public static ParticleSpawnRequest At(float x, float y, float z = 0f) => new ParticleSpawnRequest(x, y, z);

        public float X { get; }
        public float Y { get; }
        public float Z { get; }
        public int? LifeFrames { get; private set; }
        public int StartOffsetFrames { get; private set; }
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

        public ParticleSpawnRequest OnLayer(EffectLayer layer)
        {
            Layer = layer;
            return this;
        }
    }
}
