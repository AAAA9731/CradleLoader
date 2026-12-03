using System;
using CradleLoader.API;
using CradleLoader.Drawing;
using CradleLoader.Res;
using UnityEngine;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 挂在魔法对象上的一个精灵表特效。帧推进由中间层在每个 Tick 完成，用的是这次施法自己的
    /// <see cref="MagicClock"/>——时停/慢放时特效跟着慢下来，而不是按真实时间自顾自播。
    /// 换帧只换图片的取样矩形（<see cref="DrawNode.SetImageSource"/>），不重建节点。
    /// </summary>
    public sealed class MagicEffectHandle : MagicVisualHandle
    {
        private readonly MagicEffectSpec spec;
        private readonly IResourceLease<Texture2D> lease;
        private readonly DrawImage image;
        private readonly int frameCount;
        private readonly int columns;
        private readonly int frameWidth;
        private readonly int frameHeight;

        private float elapsedFrames;
        private int currentFrame = -1;
        private uint tintArgb;

        internal MagicEffectHandle(MagicObject owner, MagicEffectSpec spec, IResourceLease<Texture2D> lease)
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
            Offset = new GameVector2(spec.OffsetX, spec.OffsetY);
        }

        /// <summary>是否继续推进帧。暂停时停在当前帧上，不隐藏。</summary>
        public bool Playing { get; set; } = true;

        public bool Loop { get; set; }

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

        /// <summary>非循环特效是否已经播完最后一帧。</summary>
        public bool IsFinished => !Loop && elapsedFrames >= frameCount * StepFrames;

        /// <summary>一帧画面持续多少游戏帧。下限保证 0 或负的 <c>FramesPerStep</c> 不会让帧号除零或倒退。</summary>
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

            // 节点里只有这一张图：换帧只换取样矩形。还没构建出图片（资源就绪前构建会推迟）时退回整节点重建。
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

        /// <summary>第 <paramref name="frame"/> 帧在贴图上的取样矩形：从帧的角点加半帧偏移换成中心点。</summary>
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
