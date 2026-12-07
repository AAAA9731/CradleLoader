using System;

namespace CradleLoader.Enums
{
    /// <summary>
    /// How an enum's extended values are allocated. Each enum type has one allocation mode globally, set by the first call to
    /// <see cref="EnumsAPI.For{TEnum}(EnumAllocation)"/>; a different mode given later is rejected.
    /// </summary>
    public sealed class EnumAllocation
    {
        EnumAllocation(long? start, long? max, bool persist, Func<long, bool> isTaken)
        {
            Start = start;
            Max = max;
            Persist = persist;
            IsTaken = isTaken;
        }

        /// <summary>
        /// Allocates incrementally right after all defined values (skipping sentinels such as <c>_MAX</c> and <c>_MAXGMC</c> too).
        /// Suits enums the game uses as array indices or compares with <c>_MAX</c>; values are not persisted and are reallocated each session in registration order.
        /// </summary>
        public static EnumAllocation AfterDefined()
            => new(null, null, persist: false, null);

        /// <summary>
        /// Allocates upward from <paramref name="start"/> and writes "key → value" to <c>BepInEx/CradleLoader/enums/</c>.
        /// Only allocates forward: a value once assigned stays with its key, new keys only get numbers above every recorded value, and numbers left by removed mods are never reassigned.
        /// Suits enums whose values are written to saves: renumbering would misalign save contents.
        /// </summary>
        /// <param name="start">Start of allocation (inclusive); may be below the highest defined value, in which case defined values are skipped.</param>
        /// <param name="max">Highest allocatable value (inclusive); defaults to the underlying type's maximum. Set it when saves store the value in a narrower type, e.g. 65535 for ushort.</param>
        /// <param name="isTaken">Extra occupancy check; values for which it returns true are not allocated. Combined with "the vanilla enum defines this value". Defaults to null (no extra check).</param>
        public static EnumAllocation Persistent(long start, long? max = null, Func<long, bool> isTaken = null)
            => new(start, max, persist: true, isTaken);

        /// <summary>Highest value (inclusive); null means the underlying type's maximum.</summary>
        internal long? Max { get; }

        /// <summary>Start of the range; null means "after all defined values".</summary>
        internal long? Start { get; }


        /// <summary>Whether allocations are persisted.</summary>
        internal bool Persist { get; }

        /// <summary>
        /// Extra occupancy check, combined with "the vanilla enum defines this value": e.g. the value is already in a vanilla runtime table (Magic uses it to avoid values already in the <c>MKind</c> table).
        /// </summary>
        internal Func<long, bool> IsTaken { get; }

        internal bool SameAs(EnumAllocation other)
            => other != null && Start == other.Start && Max == other.Max && Persist == other.Persist;

        public override string ToString()
            => Start == null ? "after defined values" : $"from {Start} upwards{(Persist ? ", persisted" : "")}";
    }
}
