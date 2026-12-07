using System;
using XX;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// Handle of one playback, wrapping the game's <c>PTCThread</c> (SETTER) or <c>EffectItem</c> (single particle).
    /// Liveness uses the game's reuse guard (PTCThread compares id, EffectItem compares index), so an object recycled by the pool never stops a different effect by mistake.
    /// </summary>
    public sealed class EffectRuntime : IDisposable
    {
        private readonly EffectItem _particle;
        private readonly uint _particleIndex;
        private readonly PTCThread _timeline;
        private readonly uint _timelineId;
        private bool _stopped;

        private EffectRuntime(string key)
        {
            Key = key;
        }

        private EffectRuntime(string key, EffectItem particle, uint particleIndex)
        {
            Key = key;
            _particle = particle;
            _particleIndex = particleIndex;
        }

        private EffectRuntime(string key, PTCThread timeline, uint timelineId)
        {
            Key = key;
            _timeline = timeline;
            _timelineId = timelineId;
        }

        internal static EffectRuntime ForParticle(EffectItem item, string key) =>
            new EffectRuntime(key, item, item.index);

        internal static EffectRuntime ForTimeline(PTCThread thread, string key) =>
            new EffectRuntime(key, thread, thread.id);

        internal static EffectRuntime Completed(string key) => new EffectRuntime(key);

        /// <summary>Timeline or particle key used for playback.</summary>
        public string Key { get; }

        /// <summary>
        /// True when not stopped and the vanilla instance is still playing.
        /// </summary>
        public bool IsAlive
        {
            get
            {
                if (_stopped)
                    return false;
                if (_timeline != null)
                    return _timeline.isActive(_timelineId);
                return _particle != null && _particle.EF != null && _particle.index == _particleIndex;
            }
        }

        /// <summary>Current state: <see cref="EffectRuntimeState.Playing"/> while playing, <see cref="EffectRuntimeState.Stopped"/> if stopped explicitly, otherwise <see cref="EffectRuntimeState.Completed"/>.</summary>
        public EffectRuntimeState State
        {
            get
            {
                if (IsAlive)
                    return EffectRuntimeState.Playing;
                return _stopped ? EffectRuntimeState.Stopped : EffectRuntimeState.Completed;
            }
        }

        /// <summary>Stops playback. Calling it on an instance already stopped, finished or recycled is a safe no-op.</summary>
        public void Stop(EffectStopMode mode = EffectStopMode.IncludeSpawnedEffects)
        {
            // IsAlive already covers the stopped case.
            if (!IsAlive)
                return;

            if (_timeline != null)
                _timeline.kill(mode == EffectStopMode.TimelineOnly);
            else
                _particle.destruct();
            _stopped = true;
        }

        /// <summary>Same as <see cref="Stop"/> with the default <see cref="EffectStopMode.IncludeSpawnedEffects"/>.</summary>
        public void Dispose() => Stop();
    }
}
