using System;
using System.Collections.Generic;
using CradleLoader.Drawing.Internal;
using CradleLoader.Infra;
using UnityEngine;

namespace CradleLoader.Drawing
{
    /// <summary>Fixed parameters for creating a <see cref="DrawingSurface"/>; Space/Plane/Lifetime cannot change after creation.</summary>
    public sealed class DrawingSurfaceOptions
    {
        /// <summary>Coordinate space; defaults to <see cref="DrawSpace.Screen"/>.</summary>
        public DrawSpace Space { get; set; } = DrawSpace.Screen;

        /// <summary>Plane to draw on; defaults to <see cref="DrawPlane.Hud"/>. Must match <see cref="Space"/>, see <see cref="DrawPlane"/>.</summary>
        public DrawPlane Plane { get; set; } = DrawPlane.Hud;

        /// <summary>When to release automatically; defaults to <see cref="DrawLifetime.Scene"/>.</summary>
        public DrawLifetime Lifetime { get; set; } = DrawLifetime.Scene;

        /// <summary>
        /// Order among Screen Surfaces on the same Plane; higher is on top, ties put the later-created one on top. Nodes of different Surfaces never interleave;
        /// node order inside a Surface is set by <see cref="DrawNode.Order"/>. Map Surfaces can only use 0.
        /// </summary>
        public int ScreenOrder { get; set; }

        /// <summary>Used for internal object names and debugging; a fixed name is used when unset.</summary>
        public string DebugName { get; set; }
    }

    /// <summary>
    /// Drawing's retained-mode canvas, holding several <see cref="DrawNode"/>s; nodes regenerate geometry/glyph caches only on first build or <c>Invalidate()</c>.
    /// <see cref="Position"/>/<see cref="Visible"/> are runtime state of the whole Surface.
    /// After release (manual <see cref="Dispose"/>, or automatic on scene/map change per <see cref="DrawLifetime"/>)
    /// all members except <see cref="Dispose"/>/<see cref="IsDisposed"/> throw <see cref="ObjectDisposedException"/>, and so do its nodes.
    /// </summary>
    public sealed class DrawingSurface : IDisposable
    {
        /// <summary>Node draw order: lower Order draws first, ties in order added.</summary>
        static readonly Comparison<DrawNode> byOrderThenSequence = static (a, b) =>
            a.CurrentOrder != b.CurrentOrder ? a.CurrentOrder.CompareTo(b.CurrentOrder) : a.Sequence.CompareTo(b.Sequence);

        readonly DrawingBackend backend;

        /// <summary>Live nodes in order added.</summary>
        readonly List<DrawNode> nodes = new();

        /// <summary>Live nodes sorted by <see cref="byOrderThenSequence"/>, including hidden ones; re-sorted on each <see cref="Relayout"/>.</summary>
        readonly List<DrawNode> drawOrder = new();

        int nextSequence;
        int rebuildCount;
        DrawPoint position;
        bool visible = true;
        bool disposed;

        /// <summary>Map target being followed; at most one of this and <see cref="followTransform"/> is non-null.</summary>
        IMapDrawTarget followTarget;

        /// <summary>Unity Transform being followed (for Screen Surfaces).</summary>
        Transform followTransform;

        /// <summary>Offset of the Surface anchor from the target while following, in pixels.</summary>
        DrawPoint followOffset;

        /// <summary>Depth pinned last time; not re-pinned if unchanged.</summary>
        float followPinnedZ = float.NaN;

        /// <summary>The followed target is unavailable this frame (map actor gone, Transform's object inactive): the drawing is hidden temporarily without changing <see cref="Visible"/>.</summary>
        bool followHidden;

        /// <summary>Extra visibility check when following a Transform (e.g. a CUI custom control must lie entirely within the scroll area's visible range); when null only whether the target object is active matters.</summary>
        internal Func<bool> FollowVisible { get; set; }

        internal DrawingSurface(DrawingSurfaceOptions options)
        {
            Space = options.Space;
            Plane = options.Plane;
            Lifetime = options.Lifetime;
            ScreenOrder = options.ScreenOrder;
            DebugName = options.DebugName ?? "surface";

            ValidatePlane(Space, Plane);
            if (Space == DrawSpace.Map && ScreenOrder != 0)
            {
                throw new ArgumentException("ScreenOrder can only be used with DrawSpace.Screen.", nameof(options));
            }

            backend = Space == DrawSpace.Screen
                ? new ScreenDrawingBackend(this)
                : new MapDrawingBackend(this);
            DrawingSurfaceRegistry.Register(this);
        }

        /// <summary>Whether it has been released; <c>true</c> after manual <see cref="Dispose"/> or automatic release per <see cref="DrawLifetime"/>.</summary>
        public bool IsDisposed => disposed;

        /// <summary>Records a node: <paramref name="draw"/> is called once here and once on each <c>Invalidate()</c>.</summary>
        public DrawNode Add(Action<DrawContext> draw)
        {
            EnsureNotDisposed();
            if (draw == null)
            {
                throw new ArgumentNullException(nameof(draw));
            }

            var node = new DrawNode(this, nextSequence++, draw, backend.CreateNode);
            nodes.Add(node);
            try
            {
                Rebuild(node);
            }
            catch (Exception)
            {
                // The build callback threw: withdraw the node just registered so no empty leftover node remains.
                node.MarkDisposed();
                nodes.Remove(node);
                node.Render.Release();
                throw;
            }

            Relayout();
            return node;
        }

        /// <summary>
        /// Reruns the build callbacks of all nodes. To update a single node prefer <see cref="DrawNode.Invalidate"/>.
        /// Adding or removing nodes inside a build callback is safe: this pass only rebuilds nodes that existed at the call and are still alive.
        /// </summary>
        public void Invalidate()
        {
            EnsureNotDisposed();
            foreach (DrawNode node in nodes.ToArray())
            {
                if (!node.IsDisposed)
                {
                    Rebuild(node);
                }
            }
        }

        /// <summary>Visibility of the whole Surface.</summary>
        public bool Visible
        {
            get
            {
                EnsureNotDisposed();
                return visible;
            }
            set
            {
                EnsureNotDisposed();
                if (visible == value)
                {
                    return;
                }
                visible = value;
                backend.OnSurfaceVisibleChanged();
            }
        }

        /// <summary>
        /// Anchor of the whole Surface: GUI pixel coordinates under Screen (origin at screen center), the game's map coordinates under Map.
        /// Nodes and draw commands are relative to this anchor, in pixels.
        /// </summary>
        public DrawPoint Position
        {
            get
            {
                EnsureNotDisposed();
                return position;
            }
            set
            {
                EnsureNotDisposed();
                position = value;
                backend.OnSurfacePositionChanged();
            }
        }

        /// <summary>
        /// Makes a Map Surface follow a map target every frame: anchor = target map coordinates + <paramref name="offset"/> (pixels).
        /// Use <see cref="MapDrawTargets.Of"/> to get a target for a vanilla actor. When the target temporarily has no coordinates (actor destroyed, map changed) the drawing is hidden and reappears once it has them again;
        /// this never releases the Surface, which is still released per <see cref="DrawLifetime"/> or by manual <see cref="Dispose"/>. Calling again switches to the new target.
        /// </summary>
        /// <exception cref="InvalidOperationException">Not a Map Surface.</exception>
        public void Follow(IMapDrawTarget target, DrawPoint offset = default)
        {
            EnsureNotDisposed();
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }
            if (Space != DrawSpace.Map)
            {
                throw new InvalidOperationException("Follow(IMapDrawTarget) is only for DrawSpace.Map surfaces; screen surfaces follow a Transform.");
            }

            followTransform = null;
            followTarget = target;
            followOffset = offset;
            DrawingSurfaceRegistry.StartFollowing(this);
            UpdateFollow();
        }

        /// <summary>
        /// Makes a Screen Surface follow a Unity Transform every frame (e.g. a control on a vanilla UI): anchor = its screen position + <paramref name="offset"/> (pixels),
        /// with depth pinned just in front of it, so it follows window stacking and reordering. The drawing is hidden while the object is inactive; when the object is destroyed (UI closed) the Surface is released with it.
        /// Calling again switches to the new target.
        /// </summary>
        /// <exception cref="InvalidOperationException">Not a Screen Surface.</exception>
        public void Follow(Transform target, DrawPoint offset = default)
        {
            EnsureNotDisposed();
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }
            if (Space != DrawSpace.Screen)
            {
                throw new InvalidOperationException("Follow(Transform) is only for DrawSpace.Screen surfaces; map surfaces follow an IMapDrawTarget.");
            }

            followTarget = null;
            followTransform = target;
            followOffset = offset;
            followPinnedZ = float.NaN;
            DrawingSurfaceRegistry.StartFollowing(this);
            UpdateFollow();
        }

        /// <summary>Stops following; the anchor stays at its last position, and a drawing hidden because the target was unavailable is shown again.</summary>
        public void StopFollowing()
        {
            EnsureNotDisposed();
            followTarget = null;
            followTransform = null;
            SetFollowHidden(false);
            DrawingSurfaceRegistry.StopFollowing(this);
        }

        /// <summary>Called every frame by <see cref="DrawingSurfaceRegistry.LateUpdate"/> (after everyone has updated positions). Returns false to stop following.</summary>
        internal bool UpdateFollow()
        {
            if (disposed)
            {
                return false;
            }

            if (followTarget != null)
            {
                if (followTarget.TryGetMapPosition(out DrawPoint p))
                {
                    Position = new DrawPoint(p.X + followOffset.X, p.Y + followOffset.Y);
                    SetFollowHidden(false);
                }
                else
                {
                    SetFollowHidden(true);
                }

                return true;
            }

            if (!ReferenceEquals(followTransform, null))
            {
                // Unity's fake null: when the object is destroyed (UI closed) the Surface is released with it.
                if (followTransform == null)
                {
                    followTransform = null;
                    Dispose();
                    return false;
                }

                Vector3 pos = followTransform.position;
                Position = new DrawPoint(pos.x * XX.IN.ppu + followOffset.X, pos.y * XX.IN.ppu + followOffset.Y);
                float z = pos.z - UiDepth.CustomControlLift;
                if (z != followPinnedZ)
                {
                    followPinnedZ = z;
                    PinScreenDepth(z);
                }

                SetFollowHidden(!followTransform.gameObject.activeInHierarchy || (FollowVisible != null && !FollowVisible()));
                return true;
            }

            return false;
        }

        void SetFollowHidden(bool hidden)
        {
            if (followHidden == hidden)
            {
                return;
            }

            followHidden = hidden;
            backend.OnSurfaceVisibleChanged();
        }

        /// <summary>Releases the Surface and all its nodes. Safe to call repeatedly.</summary>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;

            foreach (DrawNode node in nodes)
            {
                node.Render.Release();
            }
            nodes.Clear();
            drawOrder.Clear();
            backend.Dispose();
            followTarget = null;
            followTransform = null;
            DrawingSurfaceRegistry.Unregister(this);
        }

        internal DrawSpace Space { get; }

        internal DrawPlane Plane { get; }

        internal DrawLifetime Lifetime { get; }

        internal int ScreenOrder { get; }

        internal string DebugName { get; }

        internal DrawingBackend Backend => backend;

        /// <summary>Draw order of live nodes (including hidden ones); backends submit in this order.</summary>
        internal IReadOnlyList<DrawNode> DrawOrder => drawOrder;

        internal IReadOnlyList<DrawNode> Nodes => nodes;

        // Used by backends to read runtime state; no release check.
        internal DrawPoint CurrentPosition => position;

        internal bool CurrentVisible => visible && !followHidden;

        /// <summary>Builds run since creation (the first build in Add and every Invalidate), for debug statistics.</summary>
        internal int RebuildCount => rebuildCount;

        /// <summary>
        /// Pins a Screen Surface's depth at <paramref name="backZ"/> (taking <see cref="CradleLoader.Infra.UiDepth.PinnedSurfaceDepth"/> forward),
        /// removing it from its plane's automatic allocation. For internal callers that draw against a vanilla UI object (CUI custom controls following their placeholder).
        /// </summary>
        internal void PinScreenDepth(float backZ)
        {
            EnsureNotDisposed();
            if (backend is not ScreenDrawingBackend screen)
            {
                throw new InvalidOperationException("Only Screen surfaces have a screen depth.");
            }

            bool wasPinned = screen.DepthPinned;
            screen.PinDepth(backZ);
            if (!wasPinned)
            {
                // Give up its range in the plane; the remaining Surfaces on the plane split it evenly again.
                DrawingSurfaceRegistry.AssignScreenBands(Plane);
            }
        }

        /// <summary>
        /// Runs the build callback once and hands the result to the backend. MTRX/fonts may be touched only once all assets are ready (<c>CLAPI.Game.Assets.IsReady</c>):
        /// before that, applying is deferred to the frame they become ready; when already ready, <c>WhenReady</c> runs synchronously right away.
        /// A deferred apply also runs <see cref="Relayout"/>: at Add time the Screen host did not exist yet, so layout was skipped.
        /// A deferred build is not applied if a newer build of the same node was started, the node was removed, or the Surface was released.
        /// </summary>
        internal void Rebuild(DrawNode node)
        {
            var context = new DrawContext();
            node.Build(context);
            context.Seal();
            IReadOnlyList<DrawOp> ops = context.Ops;
            int version = ++node.BuildVersion;

            bool synchronous = true;
            CradleLoader.API.GameSessionRuntime.WhenReady(() =>
            {
                if (node.IsDisposed || node.BuildVersion != version)
                {
                    return;
                }
                node.Render.Rebuild(ops);
                if (!synchronous)
                {
                    Relayout();
                }
            });
            synchronous = false;
            rebuildCount++;
        }

        /// <summary>Called after a node's Order/Visible/existence changes: re-sorts draw order, then has the backend reallocate depth.</summary>
        internal void Relayout()
        {
            drawOrder.Clear();
            drawOrder.AddRange(nodes);
            drawOrder.Sort(byOrderThenSequence);
            backend.Relayout();
        }

        /// <summary>Called by <see cref="DrawNode.Dispose"/>; when the Surface is already released its nodes were released with it, so it does nothing.</summary>
        internal void RemoveNode(DrawNode node)
        {
            if (disposed || !nodes.Remove(node))
            {
                return;
            }

            node.Render.Release();
            Relayout();
        }

        internal void OnCurrentMapChanged(m2d.Map2d current)
        {
            if (!disposed)
            {
                backend.OnCurrentMapChanged(current);
            }
        }

        /// <summary>Validates Screen/Map Space+Plane combinations; invalid ones throw immediately rather than silently degrading.</summary>
        static void ValidatePlane(DrawSpace space, DrawPlane plane)
        {
            bool valid = space switch
            {
                DrawSpace.Screen => plane is DrawPlane.Background or DrawPlane.Hud or DrawPlane.Overlay,
                DrawSpace.Map => plane is DrawPlane.WorldBehindActors or DrawPlane.WorldActors or DrawPlane.WorldForeground,
                _ => false,
            };

            if (!valid)
            {
                throw new NotSupportedException($"{plane} is not a valid plane for {space}.");
            }
        }

        void EnsureNotDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(DrawingSurface));
            }
        }
    }
}
