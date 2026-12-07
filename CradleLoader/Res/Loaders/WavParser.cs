// Link-compiled by .work/harness/loaderharness: may use only the base class library (BCL), no game or Unity references.
using System;
using System.Text;

namespace CradleLoader.Res.Loaders
{
    /// <summary>Parse result, fed by <see cref="AudioLoader"/> directly into <c>AudioClip.Create</c>/<c>SetData</c>.</summary>
    internal readonly struct WavData
    {
        internal WavData(float[] samples, int sampleCount, int channels, int sampleRate)
        {
            Samples = samples;
            SampleCount = sampleCount;
            Channels = channels;
            SampleRate = sampleRate;
        }

        /// <summary>Interleaved samples (one per channel in turn, as Unity's <c>AudioClip.SetData</c> expects).</summary>
        internal float[] Samples { get; }

        /// <summary>Samples per channel (not the total length of <see cref="Samples"/>).</summary>
        internal int SampleCount { get; }

        internal int Channels { get; }

        internal int SampleRate { get; }
    }

    /// <summary>Hand-written RIFF/WAVE parser (little-endian) with no third-party dependency; supports only PCM integer (8/16/24/32-bit) and IEEE float32, including the same data wrapped in WAVE_FORMAT_EXTENSIBLE.</summary>
    internal static class WavParser
    {
        /// <summary>Encoding tag in the <c>fmt </c> chunk: 1 = PCM integer, 3 = IEEE float32; any other encoding is an error, not guessed.</summary>
        private const ushort FormatPcm = 1;
        private const ushort FormatIeeeFloat = 3;

        /// <summary>WAVE_FORMAT_EXTENSIBLE (0xFFFE): the outer format code does not say the real encoding; it is in the SubFormat GUID of the fmt extension.
        /// 24-bit, multichannel and high-sample-rate files often use it, so it cannot be rejected as unsupported.</summary>
        private const ushort FormatExtensible = 0xFFFE;

        /// <summary>Offset of the SubFormat GUID inside the fmt chunk (from the payload start): after the extension's cbSize(2) + wValidBitsPerSample(2) + dwChannelMask(4).
        /// The first two GUID bytes are the format code as a little-endian ushort; the other 14 bytes do not depend on the format and are not compared.</summary>
        private const int ExtensibleSubFormatOffset = 24;

        /// <summary>Minimum size of an fmt chunk with the extension (16 base bytes + 22 extension bytes); a shorter one has no SubFormat, so the encoding cannot be determined.</summary>
        private const uint ExtensibleFmtMinSize = 40;

        internal static WavData Parse(byte[] bytes, ResourceId id)
        {
            if (bytes.Length < 12 || !HasAscii(bytes, 0, "RIFF") || !HasAscii(bytes, 8, "WAVE"))
            {
                throw new ResourceLoadException(id, "Not a valid RIFF/WAVE file (missing the RIFF/WAVE header).");
            }

            int position = 12;
            ushort audioFormat = 0;
            ushort channels = 0;
            uint sampleRate = 0;
            ushort bitsPerSample = 0;
            byte[] dataChunk = null;

            while (position + 8 <= bytes.Length)
            {
                string chunkId = Encoding.ASCII.GetString(bytes, position, 4);
                uint chunkSize = ReadUInt32(bytes, position + 4);
                int payloadStart = position + 8;

                if (payloadStart + chunkSize > bytes.Length)
                {
                    // The declared length exceeds the actual bytes (common in truncated files): tolerate and truncate instead of failing.
                    chunkSize = (uint)Math.Max(0, bytes.Length - payloadStart);
                }

                if (chunkId == "fmt ")
                {
                    audioFormat = ReadUInt16(bytes, payloadStart);
                    if (audioFormat == FormatExtensible)
                    {
                        if (chunkSize < ExtensibleFmtMinSize)
                        {
                            throw new ResourceLoadException(
                                id, $"wav fmt chunk is {chunkSize} bytes, too short for WAVE_FORMAT_EXTENSIBLE (needs at least {ExtensibleFmtMinSize} bytes to read the SubFormat).");
                        }

                        audioFormat = ReadUInt16(bytes, payloadStart + ExtensibleSubFormatOffset);
                    }

                    channels = ReadUInt16(bytes, payloadStart + 2);
                    sampleRate = ReadUInt32(bytes, payloadStart + 4);
                    bitsPerSample = ReadUInt16(bytes, payloadStart + 14);
                }
                else if (chunkId == "data")
                {
                    dataChunk = new byte[chunkSize];
                    Array.Copy(bytes, payloadStart, dataChunk, 0, (int)chunkSize);
                }

                position = payloadStart + (int)chunkSize;
                if ((chunkSize & 1) == 1)
                {
                    // RIFF chunks are word-aligned; an odd-length chunk is followed by 1 padding byte.
                    position++;
                }
            }

            if (channels == 0 || sampleRate == 0 || bitsPerSample == 0)
            {
                throw new ResourceLoadException(id, "wav is missing a valid fmt chunk.");
            }

            if (dataChunk == null)
            {
                throw new ResourceLoadException(id, "wav is missing the data chunk.");
            }

            if (audioFormat != FormatPcm && audioFormat != FormatIeeeFloat)
            {
                throw new ResourceLoadException(
                    id, $"Unsupported wav encoding (audioFormat={audioFormat}); only PCM integer and IEEE float32 are supported.");
            }

            int bytesPerSample = bitsPerSample / 8;
            if (bytesPerSample <= 0 || dataChunk.Length % (bytesPerSample * channels) != 0)
            {
                throw new ResourceLoadException(
                    id, $"wav data chunk length does not match the channel count/bit depth (bitsPerSample={bitsPerSample}, channels={channels}).");
            }

            float[] samples = DecodeSamples(dataChunk, audioFormat, bitsPerSample, id);
            return new WavData(samples, samples.Length / channels, channels, (int)sampleRate);
        }

        /// <summary>Decodes the whole data chunk into interleaved float samples in [-1, 1]; the result holds all channels, length = samples per channel × channels.</summary>
        private static float[] DecodeSamples(byte[] data, ushort audioFormat, ushort bitsPerSample, ResourceId id)
        {
            int totalSampleValues = data.Length / (bitsPerSample / 8);
            float[] samples = new float[totalSampleValues];

            if (audioFormat == FormatIeeeFloat)
            {
                if (bitsPerSample != 32)
                {
                    throw new ResourceLoadException(id, $"Unsupported IEEE float bit depth: {bitsPerSample} (only 32-bit is supported).");
                }

                for (int i = 0; i < totalSampleValues; i++)
                {
                    samples[i] = BitConverter.ToSingle(data, i * 4);
                }

                return samples;
            }

            switch (bitsPerSample)
            {
                case 8:
                    for (int i = 0; i < totalSampleValues; i++)
                    {
                        // 8-bit PCM is unsigned with 128 as zero.
                        samples[i] = (data[i] - 128) / 128f;
                    }

                    break;
                case 16:
                    for (int i = 0; i < totalSampleValues; i++)
                    {
                        samples[i] = BitConverter.ToInt16(data, i * 2) / 32768f;
                    }

                    break;
                case 24:
                    for (int i = 0; i < totalSampleValues; i++)
                    {
                        int offset = i * 3;
                        int value = data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16);
                        if ((value & 0x800000) != 0)
                        {
                            value = unchecked((int)(value | 0xFF000000));
                        }

                        samples[i] = value / 8388608f;
                    }

                    break;
                case 32:
                    for (int i = 0; i < totalSampleValues; i++)
                    {
                        samples[i] = BitConverter.ToInt32(data, i * 4) / 2147483648f;
                    }

                    break;
                default:
                    throw new ResourceLoadException(id, $"Unsupported PCM bit depth: {bitsPerSample} (only 8/16/24/32-bit are supported).");
            }

            return samples;
        }

        /// <summary>Whether <paramref name="bytes"/> holds the given ASCII tag (a RIFF four-character chunk ID) at <paramref name="offset"/>.</summary>
        private static bool HasAscii(byte[] bytes, int offset, string ascii)
        {
            for (int i = 0; i < ascii.Length; i++)
            {
                if (bytes[offset + i] != (byte)ascii[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static ushort ReadUInt16(byte[] bytes, int offset) =>
            (ushort)(bytes[offset] | (bytes[offset + 1] << 8));

        private static uint ReadUInt32(byte[] bytes, int offset) =>
            (uint)(bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16) | (bytes[offset + 3] << 24));
    }
}
