using System;
using System.Collections.Generic;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// Records the <see cref="EffectRuntime"/> instances played through it. Dispose stops those still playing (along with spawned effects),
    /// and play methods called afterwards throw ObjectDisposedException.
    /// </summary>
    public sealed class EffectScope : IDisposable
    {
        private readonly EffectAPI _api;
        private readonly List<EffectRuntime> _tracked = new List<EffectRuntime>();
        private bool _disposed;

        internal EffectScope(EffectAPI api)
        {
            _api = api;
        }

        /// <summary>Same as <see cref="EffectAPI.PlayTimeline(TimelineKey, EffectPlayRequest)"/>; an instance that plays and is still playing is recorded in this scope.</summary>
        public EffectRuntime PlayTimeline(TimelineKey key, EffectPlayRequest request)
        {
            RequireActive();
            return Track(_api.PlayTimeline(key, request));
        }

        /// <summary>Same as <see cref="EffectAPI.PlayTimeline(string, EffectPlayRequest)"/>; an instance that plays and is still playing is recorded in this scope.</summary>
        public EffectRuntime PlayTimeline(string key, EffectPlayRequest request)
        {
            RequireActive();
            return Track(_api.PlayTimeline(key, request));
        }

        /// <summary>Same as <see cref="EffectAPI.TryPlayTimeline(TimelineKey, EffectPlayRequest, out EffectRuntime, out EffectPlayFailure)"/>; an instance that plays and is still playing is recorded in this scope.</summary>
        public bool TryPlayTimeline(TimelineKey key, EffectPlayRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireActive();
            bool ok = _api.TryPlayTimeline(key, request, out runtime, out failure);
            if (ok)
                Track(runtime);
            return ok;
        }

        /// <summary>Same as <see cref="EffectAPI.TryPlayTimeline(string, EffectPlayRequest, out EffectRuntime, out EffectPlayFailure)"/>; an instance that plays and is still playing is recorded in this scope.</summary>
        public bool TryPlayTimeline(string key, EffectPlayRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireActive();
            bool ok = _api.TryPlayTimeline(key, request, out runtime, out failure);
            if (ok)
                Track(runtime);
            return ok;
        }

        /// <summary>Same as <see cref="EffectAPI.SpawnParticle(ParticleKey, ParticleSpawnRequest)"/>; an instance that plays and is still playing is recorded in this scope.</summary>
        public EffectRuntime SpawnParticle(ParticleKey key, ParticleSpawnRequest request)
        {
            RequireActive();
            return Track(_api.SpawnParticle(key, request));
        }

        /// <summary>Same as <see cref="EffectAPI.SpawnParticle(string, ParticleSpawnRequest)"/>; an instance that plays and is still playing is recorded in this scope.</summary>
        public EffectRuntime SpawnParticle(string key, ParticleSpawnRequest request)
        {
            RequireActive();
            return Track(_api.SpawnParticle(key, request));
        }

        /// <summary>Same as <see cref="EffectAPI.TrySpawnParticle(ParticleKey, ParticleSpawnRequest, out EffectRuntime, out EffectPlayFailure)"/>; an instance that plays and is still playing is recorded in this scope.</summary>
        public bool TrySpawnParticle(ParticleKey key, ParticleSpawnRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireActive();
            bool ok = _api.TrySpawnParticle(key, request, out runtime, out failure);
            if (ok)
                Track(runtime);
            return ok;
        }

        /// <summary>Same as <see cref="EffectAPI.TrySpawnParticle(string, ParticleSpawnRequest, out EffectRuntime, out EffectPlayFailure)"/>; an instance that plays and is still playing is recorded in this scope.</summary>
        public bool TrySpawnParticle(string key, ParticleSpawnRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireActive();
            bool ok = _api.TrySpawnParticle(key, request, out runtime, out failure);
            if (ok)
                Track(runtime);
            return ok;
        }

        /// <summary>Stops every instance this scope played and clears the tracking list.</summary>
        public void Stop(EffectStopMode mode = EffectStopMode.IncludeSpawnedEffects)
        {
            for (int i = 0; i < _tracked.Count; i++)
                _tracked[i].Stop(mode);
            _tracked.Clear();
        }

        /// <summary>Stops instances in this scope that are still playing (along with spawned effects); play methods called afterwards throw <see cref="ObjectDisposedException"/>.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            Stop();
        }

        private EffectRuntime Track(EffectRuntime runtime)
        {
            _tracked.RemoveAll(item => !item.IsAlive);
            if (runtime.IsAlive)
                _tracked.Add(runtime);
            return runtime;
        }

        private void RequireActive()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(EffectScope));
        }
    }
}
