namespace CradleLoader.Magic.Authoring
{
    /// <summary>
    /// Format version of <c>.cmagic</c> author files. CradleToolkit and the game side link the same file, so the version is defined only here.
    /// </summary>
    public static class MagicFormatVersion
    {
        /// <summary>Version currently written.</summary>
        public const int Current = 1;

        /// <summary>Lowest readable version.</summary>
        public const int Minimum = 1;

        /// <summary>Whether the version is between <see cref="Minimum"/> and <see cref="Current"/>.</summary>
        public static bool IsReadable(int version) => version >= Minimum && version <= Current;
    }
}
