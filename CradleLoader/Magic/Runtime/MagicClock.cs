namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Clock of one cast, in vanilla frames (<c>fcnt</c>), not seconds. Vanilla values are defined in frames.
    /// Advances once per Tick; values read within a Tick do not change.
    /// </summary>
    public sealed class MagicClock
    {
        /// <summary>Frame delta for this Tick. 1 at normal game speed, smaller during time stop or slow motion.</summary>
        public float DeltaFrames { get; private set; }

        /// <summary>Frames accumulated since the Task started.</summary>
        public float ElapsedFrames { get; private set; }

        /// <summary>Number of Ticks advanced since the Task started.</summary>
        public int Ticks { get; private set; }

        internal void Advance(float deltaFrames)
        {
            DeltaFrames = deltaFrames;
            ElapsedFrames += deltaFrames;
            Ticks++;
        }
    }
}
