namespace CradleLoader.Particles.Effects
{
    /// <summary>How <see cref="EffectRuntime.Stop"/> stops.</summary>
    public enum EffectStopMode
    {
        /// <summary>Stops only the SETTER timeline reader itself; child effects it spawned and stocked keep playing. The game's <c>PTCThread.kill(true)</c>.</summary>
        TimelineOnly,

        /// <summary>Stops along with the spawned stock child effects. The game's <c>PTCThread.kill(false)</c>.</summary>
        IncludeSpawnedEffects,
    }
}
