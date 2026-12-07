using System;
using CradleLoader.Drawing.Internal;

namespace CradleLoader.Drawing
{
    /// <summary>
    /// A node returned by one <c>DrawingSurface.Add(...)</c>. The build callback runs again and geometry/glyph caches are rebuilt only on first build or
    /// <see cref="Invalidate"/>; <see cref="Transform"/>/<see cref="Opacity"/>/
    /// <see cref="Visible"/>/<see cref="Order"/> and <see cref="SetImageSource"/> only update runtime state and do not trigger a rebuild.
    /// After the node is <see cref="Dispose"/>d or its Surface is released (manually or automatically by <see cref="DrawLifetime"/>),
    /// all members except <see cref="Dispose"/>/<see cref="IsDisposed"/> throw <see cref="ObjectDisposedException"/>.
    /// </summary>
    public sealed class DrawNode : IDisposable
    {
        readonly DrawingSurface surface;
        DrawTransform transform = DrawTransform.Identity;
        float opacity = 1f;
        bool visible = true;
        int order;
        bool disposed;

        internal DrawNode(DrawingSurface surface, int sequence, Action<DrawContext> build, Func<DrawNode, RenderNode> createRender)
        {
            this.surface = surface;
            Sequence = sequence;
            Build = build;
            Render = createRender(this);
        }

        /// <summary>The node itself or its Surface has been released.</summary>
        public bool IsDisposed => disposed || surface.IsDisposed;

        /// <summary>The node's local transform (pixels), relative to the Surface's anchor.</summary>
        public DrawTransform Transform
        {
            get
            {
                EnsureUsable();
                return transform;
            }
            set
            {
                EnsureUsable();
                transform = value;
                Render.OnTransformChanged();
            }
        }

        /// <summary>Opacity in [0, 1], multiplied with the alpha of each command's own color in the node (paths, images and text alike).</summary>
        public float Opacity
        {
            get
            {
                EnsureUsable();
                return opacity;
            }
            set
            {
                EnsureUsable();
                if (float.IsNaN(value) || value < 0f || value > 1f)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Opacity must be within [0, 1].");
                }
                opacity = value;
                Render.OnOpacityChanged();
            }
        }

        /// <summary>Whether the node is shown; defaults to <c>true</c>.</summary>
        public bool Visible
        {
            get
            {
                EnsureUsable();
                return visible;
            }
            set
            {
                EnsureUsable();
                if (visible == value)
                {
                    return;
                }
                visible = value;
                Render.OnVisibleChanged();
                surface.Relayout();
            }
        }

        /// <summary>Draw order within the Surface; higher draws later (on top). Ties draw in the order added.</summary>
        public int Order
        {
            get
            {
                EnsureUsable();
                return order;
            }
            set
            {
                EnsureUsable();
                if (order == value)
                {
                    return;
                }
                order = value;
                surface.Relayout();
            }
        }

        /// <summary>Runs the build callback again and rebuilds this node's geometry/glyph caches.</summary>
        public void Invalidate()
        {
            EnsureUsable();
            surface.Rebuild(this);
        }

        /// <summary>
        /// Changes only the source rectangle of one image in this node (texture pixels, same meaning as <see cref="DrawImageStyle.SourcePixelRect"/>) without rerunning the build callback,
        /// suitable for flipping sprite sheet frames. Images are numbered from 0 in the order of <c>DrawImage</c> calls in the build callback.
        /// Returns <c>false</c> when the node has no built content yet (building is deferred until game assets are ready) or has no such image; use <see cref="Invalidate"/> then.
        /// A later <see cref="Invalidate"/> restores what the build callback draws.
        /// </summary>
        public bool SetImageSource(int imageIndex, DrawRect sourcePixelRect)
        {
            EnsureUsable();
            return Render.SetImageSource(imageIndex, sourcePixelRect);
        }

        /// <summary>Removes and releases this node. Safe to call repeatedly; does nothing if the Surface is already released.</summary>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            surface.RemoveNode(this);
        }

        /// <summary>Sequence number of addition within the Surface: the tie-breaker for equal <see cref="Order"/>, keeping order stable.</summary>
        internal int Sequence { get; }

        internal Action<DrawContext> Build { get; }

        /// <summary>The backend's own node object: baked geometry, text and images, and their pipeline-side objects.</summary>
        internal RenderNode Render { get; }

        /// <summary>The most recently started build; a deferred build uses it to tell whether it is stale.</summary>
        internal int BuildVersion;

        // Used by backends to read runtime state; no release check, as backends only read it while the node is alive.
        internal DrawTransform CurrentTransform => transform;

        internal float CurrentOpacity => opacity;

        internal bool CurrentVisible => visible;

        internal int CurrentOrder => order;

        /// <summary>Called when the build callback throws in Add and the node is withdrawn: only marks it, without going through the Surface.</summary>
        internal void MarkDisposed() => disposed = true;

        void EnsureUsable()
        {
            if (IsDisposed)
            {
                throw new ObjectDisposedException(nameof(DrawNode));
            }
        }
    }
}
