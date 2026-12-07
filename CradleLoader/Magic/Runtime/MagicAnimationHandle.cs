using System;
using CradleLoader.Drawing;
using CradleLoader.Res;
using UnityEngine;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Sprite sheet animation attached to a <see cref="MagicObject"/>. Frames advance by this cast's <see cref="MagicClock"/>, so they slow down during time stop and slow motion.
    /// Changing frames only changes the source rectangle (<see cref="DrawNode.SetImageSource"/>); the node is not rebuilt.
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

        /// <summary>Whether frames keep advancing. When paused it stays on the current frame and is not hidden.</summary>
        public bool Playing { get; set; } = true;

        /// <summary>Whether it loops; the initial value comes from <see cref="MagicAnimationSpec.Loop"/>.</summary>
        public bool Loop { get; set; }

        /// <summary>ARGB tint.</summary>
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

        /// <summary>Whether a non-looping animation has finished its last frame.</summary>
        public bool IsFinished => !Loop && elapsedFrames >= frameCount * StepFrames;

        /// <summary>Game frames per animation frame; the lower bound avoids division by zero when <c>FramesPerStep</c> is 0 or negative.</summary>
        private float StepFrames => Math.Max(0.0001f, spec.FramesPerStep);

        /// <summary>Starts again from the first frame.</summary>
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

            // The node holds only this image, so changing frames only changes the source rectangle. If SetImageSource fails the whole node is rebuilt.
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

            // DrawRect X/Y is the center: the target rectangle is centered on the object origin, same as MagicImageHandle.
            context.DrawImage(
                image,
                new DrawRect(0f, 0f, width, height),
                new DrawImageStyle
                {
                    TintArgb = TintArgb,
                    SourcePixelRect = FrameSource(Math.Max(0, currentFrame)),
                });
        }

        /// <summary>Source rectangle of frame <paramref name="frame"/> on the texture (center format).</summary>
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
