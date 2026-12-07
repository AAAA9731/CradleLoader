using CradleLoader.Drawing;
using CradleLoader.Res;
using UnityEngine;
using XX;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Static image attached to a <see cref="MagicObject"/>. The texture is leased through CradleLoader.Res (reference counted) and returned when the handle is released.
    /// </summary>
    public sealed class MagicImageHandle : MagicVisualHandle
    {
        private readonly IResourceLease<Texture2D> lease;
        private readonly DrawImage image;

        private uint tintArgb = 0xFFFFFFFFu;
        private float pixelScale = 1f;
        private bool flipX;

        internal MagicImageHandle(MagicObject owner, IResourceLease<Texture2D> lease)
            : base(owner)
        {
            this.lease = lease;
            image = new DrawImage(lease.Value);
        }

        internal MagicImageHandle(MagicObject owner, MImage source)
            : base(owner)
        {
            image = new DrawImage((Texture2D)source.Tx);
        }

        /// <summary>ARGB tint; no tint by default.</summary>
        public uint TintArgb
        {
            get => tintArgb;
            set
            {
                tintArgb = value;
                Node?.Invalidate();
            }
        }

        /// <summary>How many pixels one texture pixel is drawn as; 1 is original size.</summary>
        public float PixelScale
        {
            get => pixelScale;
            set
            {
                pixelScale = value;
                Node?.Invalidate();
            }
        }

        /// <summary>Flips horizontally, so facing left and right does not need two images.</summary>
        public bool FlipX
        {
            get => flipX;
            set
            {
                flipX = value;
                ApplyTransform();
            }
        }

        internal override float LocalScaleX => flipX ? -1f : 1f;

        /// <summary>Width of the source image (pixels).</summary>
        public int PixelWidth => image.PixelWidth;

        /// <summary>Height of the source image (pixels).</summary>
        public int PixelHeight => image.PixelHeight;

        /// <summary>Draw callback. The node's rotation and scale are written by the base class.</summary>
        internal void Draw(DrawContext context)
        {
            float width = image.PixelWidth * pixelScale;
            float height = image.PixelHeight * pixelScale;

            // DrawRect X/Y is the center, so (0, 0) is the object origin.
            context.DrawImage(
                image,
                new DrawRect(0f, 0f, width, height),
                new DrawImageStyle { TintArgb = tintArgb });
        }

        internal override void ReleaseResources() => lease?.Dispose();
    }
}
