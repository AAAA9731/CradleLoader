using System;
using System.Collections.Generic;
using CradleLoader.Drawing.Internal;
using CradleLoader.Infra;
using UnityEngine;

namespace CradleLoader.Drawing
{
    /// <summary>创建 <see cref="DrawingSurface"/> 时的固定参数；创建后不能再改 Space/Plane/Lifetime。</summary>
    public sealed class DrawingSurfaceOptions
    {
        /// <summary>坐标空间，缺省 <see cref="DrawSpace.Screen"/>。</summary>
        public DrawSpace Space { get; set; } = DrawSpace.Screen;

        /// <summary>画在哪个平面，缺省 <see cref="DrawPlane.Hud"/>；必须和 <see cref="Space"/> 配套，见 <see cref="DrawPlane"/>。</summary>
        public DrawPlane Plane { get; set; } = DrawPlane.Hud;

        /// <summary>什么时候自动释放，缺省 <see cref="DrawLifetime.Scene"/>。</summary>
        public DrawLifetime Lifetime { get; set; } = DrawLifetime.Scene;

        /// <summary>
        /// Screen 同一 Plane 上多个 Surface 之间的顺序，越大越靠上；相同时后创建的靠上。不同 Surface 的节点不会互相穿插，
        /// Surface 内部节点顺序另见 <see cref="DrawNode.Order"/>。Map Surface 只能用 0。
        /// </summary>
        public int ScreenOrder { get; set; }

        /// <summary>用于内部对象命名与调试；不填时使用固定名称。</summary>
        public string DebugName { get; set; }
    }

    /// <summary>
    /// Drawing 的保留模式画布，持有若干 <see cref="DrawNode"/>；节点只在首次构建或 <c>Invalidate()</c> 时重新生成几何/字形缓存。
    /// <see cref="Position"/>/<see cref="Visible"/> 是整个 Surface 的运行状态。
    /// 释放之后（手动 <see cref="Dispose"/>，或按 <see cref="DrawLifetime"/> 在场景/地图切换时自动释放）
    /// 除 <see cref="Dispose"/>/<see cref="IsDisposed"/> 外的成员都抛 <see cref="ObjectDisposedException"/>，它的节点也一样。
    /// </summary>
    public sealed class DrawingSurface : IDisposable
    {
        /// <summary>节点的绘制顺序：Order 小的先画，相同时按添加顺序。</summary>
        static readonly Comparison<DrawNode> byOrderThenSequence = static (a, b) =>
            a.CurrentOrder != b.CurrentOrder ? a.CurrentOrder.CompareTo(b.CurrentOrder) : a.Sequence.CompareTo(b.Sequence);

        readonly DrawingBackend backend;

        /// <summary>存活节点，按添加顺序。</summary>
        readonly List<DrawNode> nodes = new();

        /// <summary>存活节点按 <see cref="byOrderThenSequence"/> 排好的顺序，含隐藏节点；每次 <see cref="Relayout"/> 重排。</summary>
        readonly List<DrawNode> drawOrder = new();

        int nextSequence;
        int rebuildCount;
        DrawPoint position;
        bool visible = true;
        bool disposed;

        /// <summary>正在跟随的地图目标；与 <see cref="followTransform"/> 至多一个非 null。</summary>
        IMapDrawTarget followTarget;

        /// <summary>正在跟随的 Unity Transform（Screen Surface 用）。</summary>
        Transform followTransform;

        /// <summary>跟随时 Surface 锚点相对目标的偏移，像素。</summary>
        DrawPoint followOffset;

        /// <summary>上次钉的深度；没变就不重钉。</summary>
        float followPinnedZ = float.NaN;

        /// <summary>跟随的目标这一帧不可用（地图角色没了、Transform 所在物体没激活）：画面临时隐藏，不改写 <see cref="Visible"/>。</summary>
        bool followHidden;

        /// <summary>跟随 Transform 时额外的可见判定（比如 CUI 自定义控件要整块在滚动区的可视范围里）；为 null 时只看目标物体是否激活。</summary>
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

        /// <summary>是否已释放，手动 <see cref="Dispose"/> 或按 <see cref="DrawLifetime"/> 自动释放后为 <c>true</c>。</summary>
        public bool IsDisposed => disposed;

        /// <summary>录制一个节点：<paramref name="draw"/> 在这里以及每次 <c>Invalidate()</c> 时都会被调用一次。</summary>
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
                // 构建回调抛异常：撤回刚登记的节点，不留下没有内容的残留节点。
                node.MarkDisposed();
                nodes.Remove(node);
                node.Render.Release();
                throw;
            }

            Relayout();
            return node;
        }

        /// <summary>
        /// 重新跑一遍所有节点的构建回调。只想更新单个节点时优先用 <see cref="DrawNode.Invalidate"/>。
        /// 构建回调里增删节点是安全的：本次只重建调用时已有、且仍然存活的节点。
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

        /// <summary>整个 Surface 的显隐。</summary>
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
        /// 整个 Surface 的锚点：Screen 下是 GUI 像素坐标（原点在屏幕中心），Map 下是原版地图坐标。
        /// 节点和绘制命令都相对这个锚点，单位是像素。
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
        /// 让 Map Surface 每帧贴着一个地图目标走：锚点 = 目标地图坐标 + <paramref name="offset"/>（像素）。
        /// 原版角色用 <see cref="MapDrawTargets.Of"/> 取目标。目标暂时取不到坐标（角色被销毁、换了地图）时画面隐藏，取到了再显示；
        /// 不会因此释放 Surface，释放仍按 <see cref="DrawLifetime"/> 或手动 <see cref="Dispose"/>。再次调用会换成新目标。
        /// </summary>
        /// <exception cref="InvalidOperationException">不是 Map Surface。</exception>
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
        /// 让 Screen Surface 每帧贴着一个 Unity Transform 走（例如原版界面上的某个控件）：锚点 = 它的屏幕位置 + <paramref name="offset"/>（像素），
        /// 深度钉在它稍前一点，窗口叠放、重排时跟着它走。所在物体没激活时画面隐藏；物体被销毁（界面关掉）时 Surface 随之释放。
        /// 再次调用会换成新目标。
        /// </summary>
        /// <exception cref="InvalidOperationException">不是 Screen Surface。</exception>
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

        /// <summary>停止跟随，锚点停在最后的位置；因目标不可用而临时隐藏的画面恢复显示。</summary>
        public void StopFollowing()
        {
            EnsureNotDisposed();
            followTarget = null;
            followTransform = null;
            SetFollowHidden(false);
            DrawingSurfaceRegistry.StopFollowing(this);
        }

        /// <summary>每帧由 <see cref="DrawingSurfaceRegistry.LateUpdate"/> 调用（在各方都更新完位置之后）。返回 false 表示不再跟随。</summary>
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
                // Unity 的假 null：物体被销毁（界面关掉）时 Surface 跟着收掉。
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

        /// <summary>释放 Surface 和它的全部节点。可重复调用。</summary>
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

        /// <summary>存活节点的绘制顺序（含隐藏节点），后端照它提交。</summary>
        internal IReadOnlyList<DrawNode> DrawOrder => drawOrder;

        internal IReadOnlyList<DrawNode> Nodes => nodes;

        // 后端读运行状态用，不做释放检查。
        internal DrawPoint CurrentPosition => position;

        internal bool CurrentVisible => visible && !followHidden;

        /// <summary>自创建以来跑过的构建次数（Add 的首次构建与每次 Invalidate），供调试统计。</summary>
        internal int RebuildCount => rebuildCount;

        /// <summary>
        /// 把 Screen Surface 的深度钉在 <paramref name="backZ"/>（往前占 <see cref="CradleLoader.Infra.UiDepth.PinnedSurfaceDepth"/>），
        /// 不再参与所在平面的自动分配。给要贴着某个原版 UI 对象画的内部调用方用（CUI 自定义控件跟随占位控件）。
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
                // 让出它在平面里占的那一段，同平面的其余 Surface 重新均分。
                DrawingSurfaceRegistry.AssignScreenBands(Plane);
            }
        }

        /// <summary>
        /// 跑一次构建回调并把结果交给后端。MTRX/字体只有资源全部就绪（<c>CLAPI.Game.Assets.IsReady</c>）后才能碰：
        /// 还没就绪时把落地推迟到就绪那一帧，已经就绪时 <c>WhenReady</c> 会同步立即执行。
        /// 推迟落地时补一次 <see cref="Relayout"/>：Add 当时 Screen 宿主还没建，排布被跳过了。
        /// 同一节点有更新的构建发起过、节点已移除或 Surface 已释放时，推迟的这次不再落地。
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

        /// <summary>节点的 Order/Visible/存在性变化后调用：重排绘制顺序，再让后端重新分配深度。</summary>
        internal void Relayout()
        {
            drawOrder.Clear();
            drawOrder.AddRange(nodes);
            drawOrder.Sort(byOrderThenSequence);
            backend.Relayout();
        }

        /// <summary><see cref="DrawNode.Dispose"/> 调用；Surface 已释放时节点早已随之释放，什么都不做。</summary>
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

        /// <summary>Screen/Map 合法 Space+Plane 组合校验；非法组合立即抛异常，不静默降级。</summary>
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
