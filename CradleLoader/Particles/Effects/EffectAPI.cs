using System;

namespace CradleLoader.Particles.Effects
{
    /// <summary>Effect entry point of CradleLoader.Particles: .ceffect file registration and runtime playback.</summary>
    public sealed class EffectAPI
    {
        internal EffectAPI() { }

        /// <summary>.ceffect file registration and the registered catalog.</summary>
        public EffectFileAPI Files { get; } = new EffectFileAPI();

        /// <summary>Whether key is registered as a single particle template.</summary>
        public bool ContainsParticle(ParticleKey key) => ContainsParticle(key.Value);

        /// <summary>Whether key is registered as a single particle template.</summary>
        public bool ContainsParticle(string key) => EffectPlaybackBackend.ContainsParticle(key);

        /// <summary>Whether key is registered as a SETTER timeline.</summary>
        public bool ContainsTimeline(TimelineKey key) => ContainsTimeline(key.Value);

        /// <summary>Whether key is registered as a SETTER timeline.</summary>
        public bool ContainsTimeline(string key) => EffectPlaybackBackend.ContainsTimeline(key);

        /// <summary>Whether key is registered as an attack afterimage (AGD).</summary>
        public bool ContainsAttackGhost(AttackGhostKey key) => ContainsAttackGhost(key.Value);

        /// <summary>Whether key is registered as an attack afterimage (AGD).</summary>
        public bool ContainsAttackGhost(string key) => EffectPlaybackBackend.ContainsAttackGhost(key);

        /// <summary>Plays a SETTER timeline; throws <see cref="InvalidOperationException"/> on failure.</summary>
        public EffectRuntime PlayTimeline(TimelineKey key, EffectPlayRequest request) =>
            PlayTimeline(key.Value, request);

        /// <summary>Plays a SETTER timeline; throws <see cref="InvalidOperationException"/> on failure.</summary>
        public EffectRuntime PlayTimeline(string key, EffectPlayRequest request)
        {
            if (!TryPlayTimeline(key, request, out EffectRuntime runtime, out EffectPlayFailure failure))
                throw new InvalidOperationException(EffectPlaybackBackend.DescribeFailure("timeline", key, failure));
            return runtime;
        }

        /// <summary>
        /// Plays a SETTER timeline. Recoverable failures such as no loaded map or an unregistered key return false, with the reason in failure.
        /// Throws when key is empty or request is null; when PtcST returns no thread the handle is Completed and true is still returned.
        /// </summary>
        public bool TryPlayTimeline(TimelineKey key, EffectPlayRequest request, out EffectRuntime runtime, out EffectPlayFailure failure) =>
            TryPlayTimeline(key.Value, request, out runtime, out failure);

        /// <summary>
        /// Plays a SETTER timeline. Recoverable failures such as no loaded map or an unregistered key return false, with the reason in failure.
        /// Throws when key is empty or request is null; when PtcST returns no thread the handle is Completed and true is still returned.
        /// </summary>
        public bool TryPlayTimeline(string key, EffectPlayRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireKey(key);
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            return EffectPlaybackBackend.TryPlayTimeline(key, request, out runtime, out failure);
        }

        /// <summary>Spawns a single particle; throws <see cref="InvalidOperationException"/> on failure.</summary>
        public EffectRuntime SpawnParticle(ParticleKey key, ParticleSpawnRequest request) =>
            SpawnParticle(key.Value, request);

        /// <summary>Spawns a single particle; throws <see cref="InvalidOperationException"/> on failure.</summary>
        public EffectRuntime SpawnParticle(string key, ParticleSpawnRequest request)
        {
            if (!TrySpawnParticle(key, request, out EffectRuntime runtime, out EffectPlayFailure failure))
                throw new InvalidOperationException(EffectPlaybackBackend.DescribeFailure("particle", key, failure));
            return runtime;
        }

        /// <summary>
        /// Spawns a single particle. Recoverable failures such as no loaded map, an unregistered key or a full effect container return false, with the reason in failure.
        /// Throws when key is empty or request is null.
        /// </summary>
        public bool TrySpawnParticle(ParticleKey key, ParticleSpawnRequest request, out EffectRuntime runtime, out EffectPlayFailure failure) =>
            TrySpawnParticle(key.Value, request, out runtime, out failure);

        /// <summary>
        /// Spawns a single particle. Recoverable failures such as no loaded map, an unregistered key or a full effect container return false, with the reason in failure.
        /// Throws when key is empty or request is null.
        /// </summary>
        public bool TrySpawnParticle(string key, ParticleSpawnRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireKey(key);
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            return EffectPlaybackBackend.TrySpawnParticle(key, request, out runtime, out failure);
        }

        /// <summary>Opens a playback scope; scope.Dispose() stops every instance it played.</summary>
        public EffectScope BeginScope() => new EffectScope(this);

        private static void RequireKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException(".ceffect key is required.", nameof(key));
        }
    }
}
