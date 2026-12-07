using System;

namespace CradleLoader.Particles.Effects
{
    /// <summary>CradleLoader.Particles 的特效能力入口：.ceffect 文件登记与运行时播放。</summary>
    public sealed class EffectAPI
    {
        internal EffectAPI() { }

        /// <summary>.ceffect 文件登记与已登记目录。</summary>
        public EffectFileAPI Files { get; } = new EffectFileAPI();

        /// <summary>key 是否已注册为单粒子模板。</summary>
        public bool ContainsParticle(ParticleKey key) => ContainsParticle(key.Value);

        /// <summary>key 是否已注册为单粒子模板。</summary>
        public bool ContainsParticle(string key) => EffectPlaybackBackend.ContainsParticle(key);

        /// <summary>key 是否已注册为 SETTER 时间线。</summary>
        public bool ContainsTimeline(TimelineKey key) => ContainsTimeline(key.Value);

        /// <summary>key 是否已注册为 SETTER 时间线。</summary>
        public bool ContainsTimeline(string key) => EffectPlaybackBackend.ContainsTimeline(key);

        /// <summary>key 是否已注册为攻击残影（AGD）。</summary>
        public bool ContainsAttackGhost(AttackGhostKey key) => ContainsAttackGhost(key.Value);

        /// <summary>key 是否已注册为攻击残影（AGD）。</summary>
        public bool ContainsAttackGhost(string key) => EffectPlaybackBackend.ContainsAttackGhost(key);

        /// <summary>播放一个 SETTER 时间线；失败时抛出 <see cref="InvalidOperationException"/>。</summary>
        public EffectRuntime PlayTimeline(TimelineKey key, EffectPlayRequest request) =>
            PlayTimeline(key.Value, request);

        /// <summary>播放一个 SETTER 时间线；失败时抛出 <see cref="InvalidOperationException"/>。</summary>
        public EffectRuntime PlayTimeline(string key, EffectPlayRequest request)
        {
            if (!TryPlayTimeline(key, request, out EffectRuntime runtime, out EffectPlayFailure failure))
                throw new InvalidOperationException(EffectPlaybackBackend.DescribeFailure("timeline", key, failure));
            return runtime;
        }

        /// <summary>
        /// 播放一个 SETTER 时间线。地图未加载、key 未注册等可恢复失败返回 false，原因在 failure 中。
        /// key 为空或 request 为 null 时抛异常；PtcST 没返回线程时句柄为 Completed，仍返回 true。
        /// </summary>
        public bool TryPlayTimeline(TimelineKey key, EffectPlayRequest request, out EffectRuntime runtime, out EffectPlayFailure failure) =>
            TryPlayTimeline(key.Value, request, out runtime, out failure);

        /// <summary>
        /// 播放一个 SETTER 时间线。地图未加载、key 未注册等可恢复失败返回 false，原因在 failure 中。
        /// key 为空或 request 为 null 时抛异常；PtcST 没返回线程时句柄为 Completed，仍返回 true。
        /// </summary>
        public bool TryPlayTimeline(string key, EffectPlayRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireKey(key);
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            return EffectPlaybackBackend.TryPlayTimeline(key, request, out runtime, out failure);
        }

        /// <summary>生成一个单粒子；失败时抛出 <see cref="InvalidOperationException"/>。</summary>
        public EffectRuntime SpawnParticle(ParticleKey key, ParticleSpawnRequest request) =>
            SpawnParticle(key.Value, request);

        /// <summary>生成一个单粒子；失败时抛出 <see cref="InvalidOperationException"/>。</summary>
        public EffectRuntime SpawnParticle(string key, ParticleSpawnRequest request)
        {
            if (!TrySpawnParticle(key, request, out EffectRuntime runtime, out EffectPlayFailure failure))
                throw new InvalidOperationException(EffectPlaybackBackend.DescribeFailure("particle", key, failure));
            return runtime;
        }

        /// <summary>
        /// 生成一个单粒子。地图未加载、key 未注册或特效容器已满等可恢复失败返回 false，原因在 failure 中。
        /// key 为空或 request 为 null 时抛异常。
        /// </summary>
        public bool TrySpawnParticle(ParticleKey key, ParticleSpawnRequest request, out EffectRuntime runtime, out EffectPlayFailure failure) =>
            TrySpawnParticle(key.Value, request, out runtime, out failure);

        /// <summary>
        /// 生成一个单粒子。地图未加载、key 未注册或特效容器已满等可恢复失败返回 false，原因在 failure 中。
        /// key 为空或 request 为 null 时抛异常。
        /// </summary>
        public bool TrySpawnParticle(string key, ParticleSpawnRequest request, out EffectRuntime runtime, out EffectPlayFailure failure)
        {
            RequireKey(key);
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            return EffectPlaybackBackend.TrySpawnParticle(key, request, out runtime, out failure);
        }

        /// <summary>开启一个播放 scope；scope.Dispose() 会统一停止它播放过的全部实例。</summary>
        public EffectScope BeginScope() => new EffectScope(this);

        private static void RequireKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException(".ceffect key is required.", nameof(key));
        }
    }
}
