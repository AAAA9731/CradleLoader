using System;
using XX;

namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// 一次播放的句柄，包装原版的 <c>PTCThread</c>（SETTER）或 <c>EffectItem</c>（单粒子）。
    /// 存活判定用原版的复用防护（PTCThread 比较 id，EffectItem 比较 index），对象被池回收复用后不会误停到别的效果。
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

        /// <summary>播放时用的时间线或粒子 key。</summary>
        public string Key { get; }

        /// <summary>
        /// 未停止，且原版实例仍在播放时为 true。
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

        /// <summary>当前状态：在播为 <see cref="EffectRuntimeState.Playing"/>，主动停过为 <see cref="EffectRuntimeState.Stopped"/>，否则为 <see cref="EffectRuntimeState.Completed"/>。</summary>
        public EffectRuntimeState State
        {
            get
            {
                if (IsAlive)
                    return EffectRuntimeState.Playing;
                return _stopped ? EffectRuntimeState.Stopped : EffectRuntimeState.Completed;
            }
        }

        /// <summary>停止播放。对已经停止或已经自然结束/被回收的实例调用是安全的空操作。</summary>
        public void Stop(EffectStopMode mode = EffectStopMode.IncludeSpawnedEffects)
        {
            // IsAlive 已经包含“已停止”的情况。
            if (!IsAlive)
                return;

            if (_timeline != null)
                _timeline.kill(mode == EffectStopMode.TimelineOnly);
            else
                _particle.destruct();
            _stopped = true;
        }

        /// <summary>等同于 <see cref="Stop"/>，按缺省的 <see cref="EffectStopMode.IncludeSpawnedEffects"/> 停止。</summary>
        public void Dispose() => Stop();
    }
}
