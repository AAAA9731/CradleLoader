using System;
using System.Collections.Generic;

namespace CradleLoader.Res.Mounts
{
    /// <summary>Candidate extensions to probe per <see cref="ResourceKind"/>; probe order is priority.</summary>
    internal static class ResourceKindExtensions
    {
        private static readonly string[] TextureExtensions = { ".png", ".jpg", ".jpeg" };
        private static readonly string[] PxlsExtensions = { ".pxls", ".pxl" };
        // No mp3: there is no mp3 decoder.
        private static readonly string[] AudioExtensions = { ".ogg", ".wav" };
        private static readonly string[] VideoExtensions = { ".mp4" };

        /// <summary>An empty array means no extension probing (only for <see cref="ResourceKind.Bytes"/>; the path must include its extension).</summary>
        internal static IReadOnlyList<string> CandidateExtensions(this ResourceKind kind)
        {
            switch (kind)
            {
                case ResourceKind.Texture:
                case ResourceKind.Image:
                    return TextureExtensions;
                case ResourceKind.Pxls:
                    return PxlsExtensions;
                case ResourceKind.Audio:
                    return AudioExtensions;
                case ResourceKind.Video:
                    return VideoExtensions;
                default:
                    return Array.Empty<string>();
            }
        }
    }
}
