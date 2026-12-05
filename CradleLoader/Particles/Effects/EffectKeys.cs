namespace CradleLoader.Particles.Effects
{
    /// <summary>生成代码 X.Particles 里单粒子 key 的类型，也可以直接用字符串代替。</summary>
    public readonly struct ParticleKey
    {
        public ParticleKey(string value) => Value = value;

        public string Value { get; }

        public override string ToString() => Value;
    }

    /// <summary>生成代码 X.Timelines 里 SETTER 时间线 key 的类型，也可以直接用字符串代替。</summary>
    public readonly struct TimelineKey
    {
        public TimelineKey(string value) => Value = value;

        public string Value { get; }

        public override string ToString() => Value;
    }

    /// <summary>生成代码 X.AttackGhosts 里攻击残影 key 的类型，也可以直接用字符串代替。</summary>
    public readonly struct AttackGhostKey
    {
        public AttackGhostKey(string value) => Value = value;

        public string Value { get; }

        public override string ToString() => Value;
    }
}
