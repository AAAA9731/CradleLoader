namespace CradleLoader.Particles.Effects
{
    /// <summary>Effect layer used by runtime playback.</summary>
    public enum EffectLayer
    {
        /// <summary>The map's normal world layer; the game's <c>Map2d.getEffect()</c>.</summary>
        World,

        /// <summary>The map's top composite effect layer; the game's <c>Map2d.getEffectTop()</c>.</summary>
        WorldTop,
    }
}
