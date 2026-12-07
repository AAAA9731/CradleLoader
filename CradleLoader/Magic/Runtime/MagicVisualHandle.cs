using System;
using CradleLoader.Drawing;
using UnityEngine;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Common base class of <see cref="MagicObject"/> attachments (images, sprite sheet animations). Handles are owned by the current cast and released together when the Task ends; <see cref="Dispose"/> can also release them early.
    /// <see cref="Dispose"/> is idempotent and can still be called after cancellation, convenient for cleanup in <c>finally</c>.
    /// </summary>
    public abstract class MagicVisualHandle : IDisposable
    {
        private MagicObject owner;
        private DrawNode node;
        private Vector2 offset;
        private float opacity = 1f;
        private bool visible = true;
        private int order;

        internal MagicVisualHandle(MagicObject owner)
        {
            this.owner = owner;
        }

        /// <summary>true once released.</summary>
        public bool IsDisposed => owner == null;

        /// <summary>Offset from the owning object's origin (pixels, Y up).</summary>
        public Vector2 Offset
        {
            get => offset;
            set
            {
                offset = value;
                ApplyTransform();
            }
        }

        /// <summary>Opacity.</summary>
        public float Opacity
        {
            get => opacity;
            set
            {
                opacity = value;
                DrawNode live = Node;
                if (live != null)
                {
                    live.Opacity = value;
                }
            }
        }

        /// <summary>Whether it is visible.</summary>
        public bool Visible
        {
            get => visible;
            set
            {
                visible = value;
                DrawNode live = Node;
                if (live != null)
                {
                    live.Visible = value;
                }
            }
        }

        /// <summary>Draw order within the same object; higher values draw on top.</summary>
        public int Order
        {
            get => order;
            set
            {
                order = value;
                DrawNode live = Node;
                if (live != null)
                {
                    live.Order = value;
                }
            }
        }

        /// <summary>The node if still usable. On a map change Drawing releases the node together with the Surface; afterwards it is treated as absent, avoiding ObjectDisposedException.</summary>
        internal DrawNode Node => node != null && !node.IsDisposed ? node : null;

        /// <summary>This attachment's own X scale factor, multiplied with the owning object's scale. Images use it for horizontal flipping.</summary>
        internal virtual float LocalScaleX => 1f;

        internal void Bind(DrawNode created)
        {
            node = created;
            node.Opacity = opacity;
            node.Visible = visible;
            node.Order = order;
            ApplyTransform();
        }

        /// <summary>Writes the owning object's rotation and scale, plus this attachment's own offset, into the node transform.</summary>
        internal void ApplyTransform()
        {
            DrawNode live = Node;
            if (live == null || owner == null)
            {
                return;
            }

            live.Transform = new DrawTransform(
                new DrawPoint(offset.x, offset.y),
                owner.Rotation,
                owner.Scale * LocalScaleX,
                owner.Scale);
        }

        /// <summary>Advances once per Tick; static images do nothing, animations advance frames here.</summary>
        internal virtual void Tick(MagicClock clock) { }

        /// <summary>Releases non-drawing resources (texture leases and the like).</summary>
        internal virtual void ReleaseResources() { }

        /// <summary>Releases this attachment and removes it from its object's list. Safe to call more than once.</summary>
        public void Dispose()
        {
            if (owner == null)
            {
                return;
            }

            MagicObject detachFrom = owner;
            owner = null;

            node?.Dispose();
            node = null;

            ReleaseResources();
            detachFrom.Detach(this);
        }
    }
}
