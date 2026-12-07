using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CradleLoader.Save.Format
{
    /// <summary>Encodes the partition list into the trailing container appended to the end of the vanilla save. Throws when a limit is exceeded, so a bad container is never written.</summary>
    internal static class SaveContainerWriter
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        internal static byte[] Write(IList<SavePartitionRecord> partitions)
        {
            if (partitions == null)
            {
                throw new ArgumentNullException(nameof(partitions));
            }

            if (partitions.Count > SaveFormatLimits.MaxPartitions)
            {
                throw new InvalidDataException(
                    $"Partition count {partitions.Count} exceeds the limit {SaveFormatLimits.MaxPartitions}.");
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var buffer = new List<byte>(SaveFormatLimits.HeaderSize + SaveFormatLimits.FooterSize);

            BigEndian.WriteAscii(buffer, SaveFormatLimits.Magic);
            BigEndian.WriteUInt16(buffer, SaveFormatLimits.FormatVersion);
            BigEndian.WriteUInt16(buffer, SaveFormatLimits.HeaderSize);
            BigEndian.WriteUInt32(buffer, (uint)partitions.Count);

            foreach (SavePartitionRecord partition in partitions)
            {
                AppendPartition(buffer, partition, seen);
            }

            // containerLength covers all bytes from magic to endMagic; the reader uses it to find the container start backwards from EOF.
            long containerLength = buffer.Count + SaveFormatLimits.FooterSize;
            if (containerLength > SaveFormatLimits.MaxContainerLength)
            {
                throw new InvalidDataException(
                    $"Container length {containerLength} bytes exceeds the limit {SaveFormatLimits.MaxContainerLength} bytes.");
            }

            BigEndian.WriteUInt32(buffer, (uint)containerLength);

            // The CRC covers the header + all partitions + the containerLength field itself; the remaining 12 bytes of the footer are not included.
            byte[] container = new byte[containerLength];
            buffer.CopyTo(container, 0);
            uint crc = Crc32.Compute(container, 0, buffer.Count);

            BigEndian.WriteUInt32(container, buffer.Count, crc);
            for (int i = 0; i < SaveFormatLimits.EndMagic.Length; i++)
            {
                container[buffer.Count + 4 + i] = (byte)SaveFormatLimits.EndMagic[i];
            }

            return container;
        }

        static void AppendPartition(List<byte> buffer, SavePartitionRecord partition, HashSet<string> seen)
        {
            if (partition == null)
            {
                throw new InvalidDataException("Partition record is null.");
            }

            if (!seen.Add(partition.Id))
            {
                throw new InvalidDataException($"Duplicate partition ID: {partition.Id}.");
            }

            byte[] id = Utf8.GetBytes(partition.Id ?? string.Empty);
            if (id.Length == 0 || id.Length > SaveFormatLimits.MaxIdBytes)
            {
                throw new InvalidDataException(
                    $"UTF-8 length of the partition ID must be between 1 and {SaveFormatLimits.MaxIdBytes} bytes: {partition.Id}.");
            }

            byte[] payload = partition.Payload ?? Array.Empty<byte>();
            if (payload.Length > SaveFormatLimits.MaxPartitionPayload)
            {
                throw new InvalidDataException(
                    $"Payload of partition {partition.Id} is {payload.Length} bytes, over the limit {SaveFormatLimits.MaxPartitionPayload} bytes.");
            }

            BigEndian.WriteUInt16(buffer, (ushort)id.Length);
            buffer.AddRange(id);
            BigEndian.WriteUInt16(buffer, partition.SchemaVersion);
            BigEndian.WriteUInt16(buffer, partition.Flags);
            BigEndian.WriteUInt32(buffer, (uint)payload.Length);
            BigEndian.WriteUInt32(buffer, Crc32.Compute(payload));
            buffer.AddRange(payload);
        }
    }
}
