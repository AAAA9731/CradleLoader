namespace CradleLoader.API
{
    /// <summary>Track info of the foreground background music (the game describes a track with two strings, sheet + cue, and has no object for it).</summary>
    public sealed class GameBgmTrack
    {
        internal GameBgmTrack(string timing, string cue)
        {
            Timing = timing;
            Cue = cue;
        }

        /// <summary>Audio sheet the track belongs to (the game calls it timing).</summary>
        public string Timing { get; }

        /// <summary>The track's cue name.</summary>
        public string Cue { get; }

        public override string ToString() => $"{Timing}/{Cue}";
    }
}
