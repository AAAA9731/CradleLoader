using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CradleLoader.Save.Format
{
    /// <summary>Locates the trailing container backwards from the end of the save and parses it; handles framing and CRC only, not payloads. Anything uncertain is judged corrupt.</summary>
    internal static class SaveContainerReader
    {
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        /// <param name="data">All bytes of the save; may be longer than <paramref name="length"/> (the game's ByteArray backing array often has spare room).</param>
        /// <param name="length">Number of valid bytes in the save.</param>
        internal static SaveContainerReadResult Read(byte[] data, int length)
        {
            if (data == null || length < SaveFormatLimits.FooterSize || length > data.Length)
            {
                return SaveContainerReadResult.Absent();
            }

            // No end magic means this save has no container, which is not corruption.
            if (!BigEndian.MatchesAscii(data, length, length - SaveFormatLimits.EndMagic.Length, SaveFormatLimits.EndMagic))
            {
                return SaveContainerReadResult.Absent();
            }

            int footerStart = length - SaveFormatLimits.FooterSize;
            if (!BigEndian.TryReadUInt32(data, length, footerStart, out uint declaredLength)
                || !BigEndian.TryReadUInt32(data, length, footerStart + 4, out uint declaredCrc))
            {
                return SaveContainerReadResult.Corrupt("Cannot read the container footer.");
            }

            int minimum = SaveFormatLimits.HeaderSize + SaveFormatLimits.FooterSize;
            if (declaredLength < minimum
                || declaredLength > SaveFormatLimits.MaxContainerLength
                || declaredLength > (uint)length)
            {
                return SaveContainerReadResult.Corrupt($"Invalid container length field {declaredLength}.");
            }

            int start = length - (int)declaredLength;
            if (!BigEndian.MatchesAscii(data, length, start, SaveFormatLimits.Magic))
            {
                return SaveContainerReadResult.Corrupt("No start magic at the container start computed from the footer; the end of the save was probably truncated.");
            }

            if (!BigEndian.TryReadUInt16(data, length, start + 8, out ushort formatVersion)
                || !BigEndian.TryReadUInt16(data, length, start + 10, out ushort headerSize)
                || !BigEndian.TryReadUInt32(data, length, start + 12, out uint partitionCount))
            {
                return SaveContainerReadResult.Corrupt("Cannot read the container header.");
            }

            if (formatVersion != SaveFormatLimits.FormatVersion)
            {
                return SaveContainerReadResult.Unsupported(
                    $"Container format version {formatVersion} is higher than the supported {SaveFormatLimits.FormatVersion}.");
            }

            if (headerSize != SaveFormatLimits.HeaderSize)
            {
                return SaveContainerReadResult.Corrupt($"Invalid container headerSize field {headerSize}.");
            }

            if (partitionCount > SaveFormatLimits.MaxPartitions)
            {
                return SaveContainerReadResult.Corrupt($"Partition count {partitionCount} exceeds the limit {SaveFormatLimits.MaxPartitions}.");
            }

            List<SavePartitionRecord> partitions;
            try
            {
                partitions = ReadPartitions(data, start + SaveFormatLimits.HeaderSize, footerStart, (int)partitionCount);
            }
            catch (InvalidDataException ex)
            {
                return SaveContainerReadResult.Corrupt(ex.Message);
            }

            // The CRC covers the header + all partitions + the containerLength field.
            uint actualCrc = Crc32.Compute(data, start, (int)declaredLength - 12);
            bool containerCrcOk = actualCrc == declaredCrc;

            bool anyDamaged = false;
            foreach (SavePartitionRecord partition in partitions)
            {
                if (partition.PayloadDamaged)
                {
                    anyDamaged = true;
                }
            }

            if (!containerCrcOk && !anyDamaged)
            {
                // Every payload CRC is correct, so the damage is in the framing or metadata and nothing can be trusted.
                return SaveContainerReadResult.Corrupt("Container CRC check failed, and no single partition locates the damage.");
            }

            string message = containerCrcOk
                ? null
                : "Container CRC check failed; the damage is located in specific partitions.";

            return SaveContainerReadResult.Parsed(partitions, anyDamaged, message);
        }

        static List<SavePartitionRecord> ReadPartitions(byte[] data, int offset, int end, int count)
        {
            var partitions = new List<SavePartitionRecord>(count);
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < count; i++)
            {
                if (!BigEndian.TryReadUInt16(data, end, offset, out ushort idLength))
                {
                    throw new InvalidDataException($"idLength of partition {i} is out of bounds.");
                }

                offset += 2;
                if (idLength == 0 || idLength > SaveFormatLimits.MaxIdBytes || offset + idLength > end)
                {
                    throw new InvalidDataException($"Invalid idLength field {idLength} of partition {i}.");
                }

                string id;
                try
                {
                    id = StrictUtf8.GetString(data, offset, idLength);
                }
                catch (ArgumentException)
                {
                    throw new InvalidDataException($"ID of partition {i} is not valid UTF-8.");
                }

                offset += idLength;

                if (!BigEndian.TryReadUInt16(data, end, offset, out ushort schemaVersion)
                    || !BigEndian.TryReadUInt16(data, end, offset + 2, out ushort flags)
                    || !BigEndian.TryReadUInt32(data, end, offset + 4, out uint payloadLength)
                    || !BigEndian.TryReadUInt32(data, end, offset + 8, out uint payloadCrc))
                {
                    throw new InvalidDataException($"Header of partition {id} is out of bounds.");
                }

                offset += 12;

                // Check the length before allocating, so memory is never requested for a possibly corrupted length.
                if (payloadLength > SaveFormatLimits.MaxPartitionPayload || offset + payloadLength > end)
                {
                    throw new InvalidDataException($"Invalid payloadLength field {payloadLength} of partition {id}.");
                }

                if (!seen.Add(id))
                {
                    throw new InvalidDataException($"Duplicate partition ID in the container: {id}.");
                }

                var payload = new byte[payloadLength];
                Array.Copy(data, offset, payload, 0, (int)payloadLength);
                offset += (int)payloadLength;

                partitions.Add(new SavePartitionRecord(id, schemaVersion, flags, payload)
                {
                    PayloadDamaged = Crc32.Compute(payload) != payloadCrc,
                });
            }

            if (offset != end)
            {
                throw new InvalidDataException($"Partition data does not exactly fill the container: {end - offset} bytes left.");
            }

            return partitions;
        }
    }
}
