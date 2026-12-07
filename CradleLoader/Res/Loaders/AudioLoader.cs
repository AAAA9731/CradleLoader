using System;
using System.IO;
using NVorbis;
using UnityEngine;

namespace CradleLoader.Res.Loaders
{
    /// <summary>
    /// Builds a native Unity <see cref="AudioClip"/> from wav/ogg bytes; playback is up to the mod's own <c>AudioSource</c>.
    /// ogg is decoded synchronously with NVorbis (rather than a <c>UnityWebRequestMultimedia</c> coroutine) so that <see cref="ModResources.Audio"/> stays synchronous.
    /// </summary>
    internal static class AudioLoader
    {
        internal static AudioClip FromBytes(byte[] bytes, string absolutePath, ResourceId id)
        {
            string extension = Path.GetExtension(absolutePath);

            try
            {
                if (string.Equals(extension, ".wav", StringComparison.OrdinalIgnoreCase))
                {
                    WavData wav = WavParser.Parse(bytes, id);
                    return CreateClip(id, wav.Samples, wav.SampleCount, wav.Channels, wav.SampleRate);
                }

                if (string.Equals(extension, ".ogg", StringComparison.OrdinalIgnoreCase))
                {
                    return FromOgg(bytes, id);
                }
            }
            catch (Exception ex) when (!(ex is ResourceLoadException))
            {
                // Corrupt files make the decoder and AudioClip.Create throw all kinds of exceptions; normalize them to ResourceLoadException, which non-strict mode replaces with silent placeholder audio.
                throw new ResourceLoadException(id, $"Failed to decode audio: {ex.Message}", ex);
            }

            throw new ResourceLoadException(id, $"Unsupported audio extension: \"{extension}\" (only .wav/.ogg are supported).");
        }

        private static AudioClip FromOgg(byte[] bytes, ResourceId id)
        {
            using (MemoryStream stream = new MemoryStream(bytes))
            using (VorbisReader reader = new VorbisReader(stream, false))
            {
                int channels = reader.Channels;
                int sampleRate = reader.SampleRate;
                long totalSamples = reader.TotalSamples;
                if (totalSamples <= 0 || channels <= 0)
                {
                    throw new ResourceLoadException(id, "ogg decode produced nothing (TotalSamples/Channels <= 0).");
                }

                float[] samples = new float[totalSamples * channels];
                int readTotal = 0;
                while (readTotal < samples.Length)
                {
                    int read = reader.ReadSamples(samples, readTotal, samples.Length - readTotal);
                    if (read <= 0)
                    {
                        // The stream is shorter than the TotalSamples declared in the header: truncate to what was read, no error.
                        break;
                    }

                    readTotal += read;
                }

                if (readTotal < samples.Length)
                {
                    Array.Resize(ref samples, readTotal);
                }

                return CreateClip(id, samples, readTotal / channels, channels, sampleRate);
            }
        }

        private static AudioClip CreateClip(ResourceId id, float[] samples, int sampleCount, int channels, int sampleRate)
        {
            AudioClip clip = AudioClip.Create(id.Path, sampleCount, channels, sampleRate, stream: false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
