namespace CradleLoader.Particles.Effects
{
    /// <summary>Type of single particle keys in the generated code X.Particles; a plain string works too.</summary>
    public readonly struct ParticleKey
    {
        /// <summary>Creates a key from a particle template name without checking it exists; use <see cref="EffectAPI.ContainsParticle(ParticleKey)"/> to check.</summary>
        public ParticleKey(string value) => Value = value;

        /// <summary>Particle template name, as registered in the .ceffect.</summary>
        public string Value { get; }

        public override string ToString() => Value;
    }

    /// <summary>Type of SETTER timeline keys in the generated code X.Timelines; a plain string works too.</summary>
    public readonly struct TimelineKey
    {
        /// <summary>Creates a key from a timeline name without checking it exists; use <see cref="EffectAPI.ContainsTimeline(TimelineKey)"/> to check.</summary>
        public TimelineKey(string value) => Value = value;

        /// <summary>Timeline name, as registered in the .ceffect.</summary>
        public string Value { get; }

        public override string ToString() => Value;
    }

    /// <summary>Type of attack afterimage keys in the generated code X.AttackGhosts; a plain string works too.</summary>
    public readonly struct AttackGhostKey
    {
        /// <summary>Creates a key from an attack afterimage name without checking it exists; use <see cref="EffectAPI.ContainsAttackGhost(AttackGhostKey)"/> to check.</summary>
        public AttackGhostKey(string value) => Value = value;

        /// <summary>Attack afterimage name, as registered in the .ceffect.</summary>
        public string Value { get; }

        public override string ToString() => Value;
    }
}
