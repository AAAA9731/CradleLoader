using System;
using System.Collections.Generic;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// 通过它播放的 <see cref="EffectRuntime"/> 会被记下。Dispose 时停止其中仍在播放的实例（连同派生的效果），
    /// 之后再调用播放方法抛 ObjectDisposedException。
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

        /// <summary>同 <see cref="EffectAPI.PlayTimeline(TimelineKey, EffectPlayRequest)"/>，播放成功且仍在播的实例记进本 scope。</summary>
        public EffectRuntime PlayTimeline(TimelineKey key, EffectPlayRequest request)
        {
            RequireActive();
            return Track(_api.PlayTimeline(key, request));
        }

        /// <summary>同 <see cref="EffectAPI.PlayTimeline(string, EffectPlayRequest)"/>，播放成功且仍在播的实例记进本 scope。</summary>
        public EffectRuntime PlayTimeline(string key, EffectPlayRequest request)
        {
            RequireActive();
            return Track(_api.PlayTimeline(key, request));
        }

        /// <summary>同 <see cref="EffectAPI.TryPlayTimeline(TimelineKey, EffectPlayRequest, out EffectRuntime, out EffectPlayFailure)"/>，播放成功且仍在播的实例记进本 scope。</summary>
        public bool TryPlayTimeline(TimelineKey key, EffectPlayRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireActive();
            bool ok = _api.TryPlayTimeline(key, request, out runtime, out failure);
            if (ok)
                Track(runtime);
            return ok;
        }

        /// <summary>同 <see cref="EffectAPI.TryPlayTimeline(string, EffectPlayRequest, out EffectRuntime, out EffectPlayFailure)"/>，播放成功且仍在播的实例记进本 scope。</summary>
        public bool TryPlayTimeline(string key, EffectPlayRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireActive();
            bool ok = _api.TryPlayTimeline(key, request, out runtime, out failure);
            if (ok)
                Track(runtime);
            return ok;
        }

        /// <summary>同 <see cref="EffectAPI.SpawnParticle(ParticleKey, ParticleSpawnRequest)"/>，播放成功且仍在播的实例记进本 scope。</summary>
        public EffectRuntime SpawnParticle(ParticleKey key, ParticleSpawnRequest request)
        {
            RequireActive();
            return Track(_api.SpawnParticle(key, request));
        }

        /// <summary>同 <see cref="EffectAPI.SpawnParticle(string, ParticleSpawnRequest)"/>，播放成功且仍在播的实例记进本 scope。</summary>
        public EffectRuntime SpawnParticle(string key, ParticleSpawnRequest request)
        {
            RequireActive();
            return Track(_api.SpawnParticle(key, request));
        }

        /// <summary>同 <see cref="EffectAPI.TrySpawnParticle(ParticleKey, ParticleSpawnRequest, out EffectRuntime, out EffectPlayFailure)"/>，播放成功且仍在播的实例记进本 scope。</summary>
        public bool TrySpawnParticle(ParticleKey key, ParticleSpawnRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireActive();
            bool ok = _api.TrySpawnParticle(key, request, out runtime, out failure);
            if (ok)
                Track(runtime);
            return ok;
        }

        /// <summary>同 <see cref="EffectAPI.TrySpawnParticle(string, ParticleSpawnRequest, out EffectRuntime, out EffectPlayFailure)"/>，播放成功且仍在播的实例记进本 scope。</summary>
        public bool TrySpawnParticle(string key, ParticleSpawnRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireActive();
            bool ok = _api.TrySpawnParticle(key, request, out runtime, out failure);
            if (ok)
                Track(runtime);
            return ok;
        }

        /// <summary>停止本 scope 播放过的全部实例，并清空跟踪列表。</summary>
        public void Stop(EffectStopMode mode = EffectStopMode.IncludeSpawnedEffects)
        {
            for (int i = 0; i < _tracked.Count; i++)
                _tracked[i].Stop(mode);
            _tracked.Clear();
        }

        /// <summary>停止本 scope 里仍在播放的实例（连同派生效果），之后再调用播放方法抛 <see cref="ObjectDisposedException"/>。</summary>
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
