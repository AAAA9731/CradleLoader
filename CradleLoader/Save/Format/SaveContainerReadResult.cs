using System.Collections.Generic;

namespace CradleLoader.Save.Format
{
    internal enum SaveContainerStatus
    {
        /// <summary>存档末尾没有容器：原版存档，或没装 CradleLoader 时存的档。</summary>
        Absent,

        /// <summary>framing 与全部 CRC 都通过。</summary>
        Ok,

        /// <summary>framing 完好，个别分区 payload 的 CRC 不符；其余分区可用。</summary>
        PartiallyCorrupt,

        /// <summary>framing 或元数据本身坏了，整个容器不可解释。</summary>
        Corrupt,

        /// <summary>容器由更高版本的 CradleLoader 写出，本版本不认识它的 framing。</summary>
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
