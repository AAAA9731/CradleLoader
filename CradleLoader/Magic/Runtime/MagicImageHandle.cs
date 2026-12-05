using CradleLoader.Drawing;
using CradleLoader.Res;
using UnityEngine;
using XX;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 挂在 <see cref="MagicObject"/> 上的静态图片。纹理经 CradleLoader.Res 取得租约（引用计数），句柄释放时归还。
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

        /// <summary>ARGB 染色，默认不染。</summary>
        public uint TintArgb
        {
            get => tintArgb;
            set
            {
                tintArgb = value;
                Node?.Invalidate();
            }
        }

        /// <summary>一个纹理像素画成多少像素；1 为原尺寸。</summary>
        public float PixelScale
        {
            get => pixelScale;
            set
            {
                pixelScale = value;
                Node?.Invalidate();
            }
        }

        /// <summary>水平翻转。做左右两个朝向时不必准备两张图。</summary>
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

        /// <summary>原图宽度（像素）。</summary>
        public int PixelWidth => image.PixelWidth;

        /// <summary>原图高度（像素）。</summary>
        public int PixelHeight => image.PixelHeight;

        /// <summary>绘制回调。节点的旋转和缩放由基类写入。</summary>
        internal void Draw(DrawContext context)
        {
            float width = image.PixelWidth * pixelScale;
            float height = image.PixelHeight * pixelScale;

            // DrawRect 的 X/Y 是中心点，所以 (0, 0) 即对象原点。
            context.DrawImage(
                image,
                new DrawRect(0f, 0f, width, height),
                new DrawImageStyle { TintArgb = tintArgb });
        }

        internal override void ReleaseResources() => lease?.Dispose();
    }
}
