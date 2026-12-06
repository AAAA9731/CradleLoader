using System;
using CradleLoader.Drawing;
using CradleLoader.Res;
using UnityEngine;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 挂在 <see cref="MagicObject"/> 上的精灵表动画。帧按本次施法的 <see cref="MagicClock"/> 推进，时停、慢放时一起慢。
    /// 换帧只改取样矩形（<see cref="DrawNode.SetImageSource"/>），不重建节点。
    /// </summary>
    public sealed class MagicAnimationHandle : MagicVisualHandle
    {
        private readonly MagicAnimationSpec spec;
        private readonly IResourceLease<Texture2D> lease;
        private readonly DrawImage image;
        private readonly int frameCount;
        private readonly int columns;
        private readonly int frameWidth;
        private readonly int frameHeight;

        private float elapsedFrames;
        private int currentFrame = -1;
        private uint tintArgb;

        internal MagicAnimationHandle(MagicObject owner, MagicAnimationSpec spec, IResourceLease<Texture2D> lease)
            : base(owner)
        {
            this.spec = spec;
            this.lease = lease;
            image = new DrawImage(lease.Value);

            columns = Math.Max(1, spec.Columns);
            int rows = Math.Max(1, spec.Rows);
            frameCount = spec.EffectiveFrameCount;
            frameWidth = Math.Max(1, image.PixelWidth / columns);
            frameHeight = Math.Max(1, image.PixelHeight / rows);

            Loop = spec.Loop;
            TintArgb = spec.TintArgb;
            Offset = new Vector2(spec.OffsetX, spec.OffsetY);
        }

        /// <summary>是否继续推进帧。暂停时停在当前帧上，不隐藏。</summary>
        public bool Playing { get; set; } = true;

        /// <summary>是否循环播放，初值来自 <see cref="MagicAnimationSpec.Loop"/>。</summary>
        public bool Loop { get; set; }

        /// <summary>ARGB 染色。</summary>
        public uint TintArgb
        {
            get => tintArgb;
            set
            {
                if (tintArgb == value)
                {
                    return;
                }

                tintArgb = value;
                Node?.Invalidate();
            }
        }

        /// <summary>非循环动画是否已经播完最后一帧。</summary>
        public bool IsFinished => !Loop && elapsedFrames >= frameCount * StepFrames;

        /// <summary>一帧持续的游戏帧数，下限保证 <c>FramesPerStep</c> 为 0 或负数时不会除零。</summary>
        private float StepFrames => Math.Max(0.0001f, spec.FramesPerStep);

        /// <summary>回到第一帧重新播。</summary>
        public void Restart()
        {
            elapsedFrames = 0f;
            Playing = true;
            UpdateFrame();
        }

        internal override void Tick(MagicClock clock)
        {
            if (!Playing || clock == null)
            {
                return;
            }

            elapsedFrames += clock.DeltaFrames;
            UpdateFrame();
        }

        private void UpdateFrame()
        {
            int frame = (int)(elapsedFrames / StepFrames);

            if (frame >= frameCount)
            {
                if (Loop)
                {
                    frame = frameCount == 0 ? 0 : frame % frameCount;
                }
                else
                {
                    frame = frameCount - 1;
                    Playing = false;
                }
            }

            if (frame == currentFrame)
            {
                return;
            }

            currentFrame = frame;

            // 节点里只有这一张图，换帧只改取样矩形。SetImageSource 失败时整节点重建。
            DrawNode node = Node;
            if (node != null && !node.SetImageSource(0, FrameSource(frame)))
            {
                node.Invalidate();
            }
        }

        internal void Draw(DrawContext context)
        {
            float width = frameWidth * spec.PixelScale;
            float height = frameHeight * spec.PixelScale;

            // DrawRect 的 X/Y 是中心点：目标矩形以对象原点为中心，与 MagicImageHandle 一致。
            context.DrawImage(
                image,
                new DrawRect(0f, 0f, width, height),
                new DrawImageStyle
                {
                    TintArgb = TintArgb,
                    SourcePixelRect = FrameSource(Math.Max(0, currentFrame)),
                });
        }

        /// <summary>第 <paramref name="frame"/> 帧在贴图上的取样矩形（中心点格式）。</summary>
        private DrawRect FrameSource(int frame)
        {
            int column = frame % columns;
            int row = frame / columns;
            return new DrawRect(
                column * frameWidth + frameWidth * 0.5f,
                row * frameHeight + frameHeight * 0.5f,
                frameWidth,
                frameHeight);
        }

        internal override void ReleaseResources() => lease?.Dispose();
    }
}
