namespace CradleLoader.Particles.Effects
{
    /// <summary>Recoverable failure reasons of <c>TryPlayTimeline</c> / <c>TrySpawnParticle</c>.</summary>
    public enum EffectPlayFailure
    {
        /// <summary>No failure.</summary>
        None,

        /// <summary>No map is loaded, or the target layer's effect container is not ready yet.</summary>
        MapNotLoaded,

        /// <summary>The requested key is not registered in the game's Particle/SETTER catalog.</summary>
        KeyNotFound,

        /// <summary>The target effect container is full. Only returned by TrySpawnParticle.</summary>
        EffectContainerFull,

        /// <summary>The followed IMapDrawTarget cannot give a map position right now (TryGetMapPosition returned false). Only returned by TryPlayTimeline.</summary>
        TargetUnavailable,
    }
}
