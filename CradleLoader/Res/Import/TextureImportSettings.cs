using UnityEngine;

namespace CradleLoader.Res.Import
{
    /// <summary>
    /// Texture import settings, matching the <c>"texture"</c> section of sidecar JSON metadata; field defaults are the built-in defaults.
    /// <see cref="WrapMode"/> defaults to <c>Clamp</c> (the game uses <c>Repeat</c>) to avoid bleeding at atlas edges.
    /// </summary>
    internal sealed class TextureImportSettings
    {
        public FilterMode FilterMode = FilterMode.Point;
        public TextureWrapMode WrapMode = TextureWrapMode.Clamp;
        public bool Mipmaps = false;
        public bool Readable = false;
        public bool SRGB = true;

        /// <summary>Has no effect: <c>Texture2D.LoadImage</c> picks the pixel format from the image content. Kept so the <c>"format"</c> key in JSON passes validation.</summary>
        public TextureFormat Format = TextureFormat.ARGB32;

        public int AnisoLevel = 0;
        public TextureCompression Compress = TextureCompression.None;
    }

    /// <summary>Values of <see cref="TextureImportSettings.Compress"/>, matching the two levels supported by <c>Texture2D.Compress(bool)</c>.</summary>
    internal enum TextureCompression
    {
        None,
        Normal,
        HighQuality,
    }
}
