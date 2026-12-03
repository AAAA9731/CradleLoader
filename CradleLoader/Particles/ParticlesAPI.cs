using CradleLoader.Particles.Effects;

namespace CradleLoader.Particles
{
    /// <summary>CradleLoader.Particles 对外 API 根入口。</summary>
    public static class ParticlesAPI
    {
        public static EffectAPI Effects { get; } = new EffectAPI();
    }
}
