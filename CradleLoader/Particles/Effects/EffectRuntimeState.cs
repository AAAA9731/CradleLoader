namespace CradleLoader.Particles.Effects
{
    /// <summary>Lifecycle state of an <see cref="EffectRuntime"/>.</summary>
    public enum EffectRuntimeState
    {
        /// <summary>Still playing.</summary>
        Playing,

        /// <summary>Stopped explicitly by <see cref="EffectRuntime.Stop"/> or <see cref="EffectRuntime.Dispose"/>.</summary>
        Stopped,

        /// <summary>Finished naturally in the game (or the underlying object was reused for another effect).</summary>
        Completed,
    }
}
