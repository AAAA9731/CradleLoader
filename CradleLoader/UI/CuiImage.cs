using System;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// Puts an <see cref="MImage"/> into a <see cref="DsnDataImg"/> (for the .cui image control).
    /// <c>UvRect</c> is actually a texture pixel rectangle (not normalized UV), and the drawn size is UvRect × scale (independent of swidth/sheight);
    /// this converts the normalized Uv to a pixel rectangle and multiplies scale by the factor that fits the image proportionally into the declared Width×Height.
    /// </summary>
    public static class CuiImage
    {
        /// <summary>Puts <paramref name="image"/> into <paramref name="data"/> and converts UvRect and scale.</summary>
        /// <param name="data">The image control data to fill; must not be null.</param>
        /// <param name="image">When null, MI stays null; nothing is drawn and nothing throws.</param>
        /// <param name="uvX">Normalized Uv start x, multiplied by the texture width to get pixels.</param>
        /// <param name="uvY">Normalized Uv start y, multiplied by the texture height to get pixels.</param>
        /// <param name="uvW">Normalized Uv width; &lt;= 0 means 1.</param>
        /// <param name="uvH">Normalized Uv height; &lt;= 0 means 1.</param>
        /// <param name="boxWidth">Declared width (swidth); &lt;= 0 means no fitting.</param>
        /// <param name="boxHeight">Declared height (sheight); same as above.</param>
        /// <param name="scale">User scale factor, applied on top of the "fill the declared size" base.</param>
        public static void Assign(DsnDataImg data, MImage image,
            float uvX, float uvY, float uvW, float uvH,
            float boxWidth, float boxHeight, float scale)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            data.MI = image;
            data.scale = scale;

            if (image == null)
            {
                return;
            }

            int textureWidth = image.width;
            int textureHeight = image.height;
            if (textureWidth <= 0 || textureHeight <= 0)
            {
                return;
            }

            if (uvW <= 0f)
            {
                uvW = 1f;
            }
            if (uvH <= 0f)
            {
                uvH = 1f;
            }

            float sourceWidth = uvW * textureWidth;
            float sourceHeight = uvH * textureHeight;
            data.UvRect = new Rect(uvX * textureWidth, uvY * textureHeight, sourceWidth, sourceHeight);

            if (boxWidth > 0f && boxHeight > 0f)
            {
                data.scale = scale * Mathf.Min(boxWidth / sourceWidth, boxHeight / sourceHeight);
            }
        }
    }
}
