using System;
using CradleLoader.Res.Import;
using UnityEngine;

namespace CradleLoader.Res.Loaders
{
    /// <summary>
    /// Builds a <see cref="Texture2D"/> from PNG/JPG bytes, driven by <see cref="TextureImportSettings"/> (see <see cref="ImportMetaResolver.ResolveTexture"/>).
    /// Built the same way as the game's <c>PixelLiner.PxlImage.createFromPngRawData</c>, except <c>wrapMode</c> defaults to <c>Clamp</c> (the game uses <c>Repeat</c>) to avoid bleeding at atlas edges; <see cref="TextureImportSettings.Format"/> has no effect because <c>Texture2D.LoadImage</c> picks the pixel format from the image content.
    /// </summary>
    internal static class TextureLoader
    {
        internal static Texture2D FromBytes(byte[] bytes, ResourceId id, TextureImportSettings settings)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.ARGB32, mipChain: settings.Mipmaps, linear: !settings.SRGB)
            {
                filterMode = settings.FilterMode,
                wrapMode = settings.WrapMode,
                anisoLevel = settings.AnisoLevel,
            };

            bool ok;
            try
            {
                ok = texture.LoadImage(bytes, markNonReadable: false);
            }
            catch (Exception ex)
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw new ResourceLoadException(id, $"Failed to decode image: {id}", ex);
            }

            if (!ok)
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw new ResourceLoadException(id, $"Not valid PNG/JPG data: {id}");
            }

            if (settings.Compress != TextureCompression.None)
            {
                // Compress needs the texture still readable; must run before Apply(makeNoLongerReadable) below.
                try
                {
                    texture.Compress(highQuality: settings.Compress == TextureCompression.HighQuality);
                }
                catch (Exception ex)
                {
                    // A compression failure (for example a size not a multiple of 4) must not fail the whole texture load; just skip it.
                    Plugin.Logger.LogWarning($"[CradleLoader.Res] {id} failed to compress; skipped: {ex.Message}");
                }
            }

            texture.Apply(updateMipmaps: settings.Mipmaps, makeNoLongerReadable: !settings.Readable);
            texture.name = id.Path;
            return texture;
        }
    }
}
