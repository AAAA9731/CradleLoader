using System;

namespace CradleLoader.Particles.Effects
{
    /// <summary>One single particle spawn request: position, layer, life and start offset.</summary>
    public sealed class ParticleSpawnRequest
    {
        private ParticleSpawnRequest(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>Request to spawn a single particle at map position (<paramref name="x"/>, <paramref name="y"/>) (tiles).</summary>
        public static ParticleSpawnRequest At(float x, float y, float z = 0f) => new ParticleSpawnRequest(x, y, z);

        /// <summary>Spawn X in map coordinates (tiles).</summary>
        public float X { get; }
        /// <summary>Spawn Y in map coordinates (tiles).</summary>
        public float Y { get; }
        /// <summary>Extra argument passed as is to the game's <c>PtcN</c> as <c>_z</c>; its meaning depends on the particle template; 0 by default.</summary>
        public float Z { get; }
        /// <summary>Life in frames set with <see cref="WithLife"/>; when <c>null</c>, the template's <c>maxt</c> is used (rounded up, at least 1).</summary>
        public int? LifeFrames { get; private set; }
        /// <summary>Start offset in frames, passed as is to the game's <c>PtcN</c> as <c>_saf</c>.</summary>
        public int StartOffsetFrames { get; private set; }
        /// <summary>Effect layer to spawn on; <see cref="EffectLayer.World"/> by default, change with <see cref="OnLayer"/>.</summary>
        public EffectLayer Layer { get; private set; } = EffectLayer.World;

        /// <summary>
        /// Explicitly overrides the life in frames (at least 1, otherwise throws ArgumentOutOfRangeException). Only takes effect when the template declares <c>time maxt</c> (the game's rep_time);
        /// when not set, the template's <c>maxt</c> is used.
        /// </summary>
        public ParticleSpawnRequest WithLife(int frames)
        {
            if (frames < 1)
                throw new ArgumentOutOfRangeException(nameof(frames));
            LifeFrames = frames;
            return this;
        }

        /// <summary>Delays the start by frames frames (not negative). Shares the start offset with WithStartAge; the later call wins.</summary>
        public ParticleSpawnRequest WithDelay(int frames)
        {
            if (frames < 0)
                throw new ArgumentOutOfRangeException(nameof(frames));
            StartOffsetFrames = frames;
            return this;
        }

        /// <summary>Starts as if frames frames have already passed (not negative). Shares the start offset with WithDelay; the later call wins.</summary>
        public ParticleSpawnRequest WithStartAge(int frames)
        {
            if (frames < 0)
                throw new ArgumentOutOfRangeException(nameof(frames));
            StartOffsetFrames = -frames;
            return this;
        }

        /// <summary>Sets the effect layer to spawn on; <see cref="EffectLayer.World"/> by default. Returns itself for chaining.</summary>
        public ParticleSpawnRequest OnLayer(EffectLayer layer)
        {
            Layer = layer;
            return this;
        }
    }
}
