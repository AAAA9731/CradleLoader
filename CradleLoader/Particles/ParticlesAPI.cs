using CradleLoader.Particles.Effects;

namespace CradleLoader.Particles
{
    /// <summary>CradleLoader.Particles 对外 API 根入口。</summary>
    public static class ParticlesAPI
    {
        /// <summary>特效入口：登记 .ceffect 文件，在地图上播放 SETTER 时间线和单粒子。</summary>
        public static EffectAPI Effects { get; } = new EffectAPI();
    }
}
