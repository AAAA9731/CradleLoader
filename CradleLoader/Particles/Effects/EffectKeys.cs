namespace CradleLoader.Particles.Effects
{
    /// <summary>生成代码 X.Particles 里单粒子 key 的类型，也可以直接用字符串代替。</summary>
    public readonly struct ParticleKey
    {
        /// <summary>用粒子模板名构造 key，不检查是否存在；查存在用 <see cref="EffectAPI.ContainsParticle(ParticleKey)"/>。</summary>
        public ParticleKey(string value) => Value = value;

        /// <summary>粒子模板名，即 .ceffect 里登记的名字。</summary>
        public string Value { get; }

        public override string ToString() => Value;
    }

    /// <summary>生成代码 X.Timelines 里 SETTER 时间线 key 的类型，也可以直接用字符串代替。</summary>
    public readonly struct TimelineKey
    {
        /// <summary>用时间线名构造 key，不检查是否存在；查存在用 <see cref="EffectAPI.ContainsTimeline(TimelineKey)"/>。</summary>
        public TimelineKey(string value) => Value = value;

        /// <summary>时间线名，即 .ceffect 里登记的名字。</summary>
        public string Value { get; }

        public override string ToString() => Value;
    }

    /// <summary>生成代码 X.AttackGhosts 里攻击残影 key 的类型，也可以直接用字符串代替。</summary>
    public readonly struct AttackGhostKey
    {
        /// <summary>用攻击残影名构造 key，不检查是否存在；查存在用 <see cref="EffectAPI.ContainsAttackGhost(AttackGhostKey)"/>。</summary>
        public AttackGhostKey(string value) => Value = value;

        /// <summary>攻击残影名，即 .ceffect 里登记的名字。</summary>
        public string Value { get; }

        public override string ToString() => Value;
    }
}
