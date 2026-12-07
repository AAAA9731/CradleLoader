using System.Collections.Generic;

namespace CradleLoader.Save.Format
{
    internal enum SaveContainerStatus
    {
        /// <summary>No container at the end of the save: a vanilla save, or one saved without CradleLoader installed.</summary>
        Absent,

        /// <summary>Framing and all CRCs pass.</summary>
        Ok,

        /// <summary>Framing is intact but some partition payload CRCs do not match; the other partitions are usable.</summary>
        PartiallyCorrupt,

        /// <summary>The framing or metadata itself is broken; the whole container cannot be interpreted.</summary>
        Corrupt,

        /// <summary>The container was written by a newer CradleLoader whose framing this version does not know.</summary>
        UnsupportedFormat,
    }

    internal sealed class SaveContainerReadResult
    {
        SaveContainerReadResult(SaveContainerStatus status, string message)
        {
            Status = status;
            Message = message;
            Partitions = new List<SavePartitionRecord>();
        }

        internal SaveContainerStatus Status { get; }

        internal string Message { get; }

        internal List<SavePartitionRecord> Partitions { get; }

        internal static SaveContainerReadResult Absent() =>
            new SaveContainerReadResult(SaveContainerStatus.Absent, null);

        internal static SaveContainerReadResult Corrupt(string message) =>
            new SaveContainerReadResult(SaveContainerStatus.Corrupt, message);

        internal static SaveContainerReadResult Unsupported(string message) =>
            new SaveContainerReadResult(SaveContainerStatus.UnsupportedFormat, message);

        internal static SaveContainerReadResult Parsed(List<SavePartitionRecord> partitions, bool anyDamaged, string message)
        {
            var result = new SaveContainerReadResult(anyDamaged ? SaveContainerStatus.PartiallyCorrupt : SaveContainerStatus.Ok, message);

            result.Partitions.AddRange(partitions);
            return result;
        }
    }
}
