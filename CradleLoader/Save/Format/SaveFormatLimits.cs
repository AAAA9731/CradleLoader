namespace CradleLoader.Save.Format
{
    /// <summary>Constants and limits of the container format. On read, length fields are checked against the limits before allocating, so a corrupted length field never requests gigabytes.</summary>
    internal static class SaveFormatLimits
    {
        /// <summary>Container start magic.</summary>
        internal const string Magic = "CRADLSAV";

        /// <summary>Container end magic, used to locate the container backwards from EOF.</summary>
        internal const string EndMagic = "CLSVEND!";

        /// <summary>Container format version written now.</summary>
        internal const ushort FormatVersion = 1;

        /// <summary>magic(8) + formatVersion(2) + headerSize(2) + partitionCount(4).</summary>
        internal const int HeaderSize = 16;

        /// <summary>containerLength(4) + containerCrc32(4) + endMagic(8).</summary>
        internal const int FooterSize = 16;

        internal const int MaxPartitions = 1024;

        internal const int MaxPartitionPayload = 4 * 1024 * 1024;

        internal const int MaxContainerLength = 16 * 1024 * 1024;

        /// <summary>Maximum length of a partition ID, in UTF-8 bytes.</summary>
        internal const int MaxIdBytes = 128;
    }
}
