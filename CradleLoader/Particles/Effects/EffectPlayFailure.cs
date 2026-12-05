namespace CradleLoader.Particles.Effects
{
    /// <summary><c>TryPlayTimeline</c> / <c>TrySpawnParticle</c> 的可恢复失败原因。</summary>
    public enum EffectPlayFailure
    {
        /// <summary>没有失败。</summary>
        None,

        /// <summary>当前没有已加载的地图，或目标层的特效容器尚未就绪。</summary>
        MapNotLoaded,

        /// <summary>请求的 key 未在原版 Particle/SETTER 目录中注册。</summary>
        KeyNotFound,

        /// <summary>目标特效容器已满。只由 TrySpawnParticle 返回。</summary>
        EffectContainerFull,

        /// <summary>跟随的 IMapDrawTarget 此刻取不到地图坐标（TryGetMapPosition 返回 false）。只由 TryPlayTimeline 返回。</summary>
        TargetUnavailable,
    }
}
