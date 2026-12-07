namespace CradleLoader.Particles.Effects
{
    /// <summary>
    /// What happens to the timeline after the followed <see cref="CradleLoader.Drawing.IMapDrawTarget"/> returns false (temporarily unavailable, left the map, or invalid).
    /// The game's SETTER thread only has two states, keep playing or killed; there is no hide option.
    /// </summary>
    public enum EffectTargetLostBehavior
    {
        /// <summary>
        /// Stops the timeline; child particles already spawned play to the end. The game's <c>PTCThread.kill(true)</c>.
        /// </summary>
        StopTimeline,

        /// <summary>
        /// Does not reposition; the timeline keeps running per its script and child particles stay at the last followed position. This is what the game does when a listener gives no position (<c>PosEffectReposit.z = 0</c>).
        /// </summary>
        Freeze,

        /// <summary>Clears stock child particles too, so they vanish from the screen immediately. The game's <c>PTCThread.kill(false)</c>.</summary>
        StopAll,
    }
}
