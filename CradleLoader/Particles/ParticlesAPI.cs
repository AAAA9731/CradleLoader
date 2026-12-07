using CradleLoader.Particles.Effects;

namespace CradleLoader.Particles
{
    /// <summary>Root entry point of the CradleLoader.Particles public API.</summary>
    public static class ParticlesAPI
    {
        /// <summary>Effects: register .ceffect files and play SETTER timelines and single particles on the map.</summary>
        public static EffectAPI Effects { get; } = new EffectAPI();
    }
}
