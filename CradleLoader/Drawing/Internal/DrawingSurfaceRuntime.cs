using System;
using System.Collections.Generic;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// 一个 Surface 的完整生命周期管理：构建回调的重放、Order/Visible 变化触发的重新排布，
    /// 以及（仅 Map）跟随目标的驱动。节点表和节点状态在后端（<see cref="DrawingBackend"/>）里，
    /// <see cref="DrawingSurface"/>/<see cref="DrawNode"/> 都只是薄包装。
    /// </summary>
    internal sealed class DrawingSurfaceRuntime : IDisposable
    {
        readonly DrawingBackend backend;
        int nextNodeId;
        readonly string debugName;
        DrawPoint position;
        bool visible = true;
        bool followVisible = true;
        bool backendVisible = true;
        MapFollowRuntime activeFollow;
        int rebuildCount;
        bool disposed;

        internal DrawingSurfaceRuntime(DrawingSurfaceOptions options)
        {
            Space = options.Space;
            Plane = options.Plane;
            Lifetime = options.Lifetime;
            ScreenOrder = options.ScreenOrder;
            debugName = options.DebugName ?? "surface";

            DrawSpaceRules.Validate(Space, Plane);
            if (Space == DrawSpace.Map && ScreenOrder != 0)
            {
                throw new ArgumentException("ScreenOrder can only be used with DrawSpace.Screen.", nameof(options));
            }

            backend = Space == DrawSpace.Screen
                ? new ScreenDrawingBackend(Plane, ScreenOrder, debugName)
                : new MapDrawingBackend(Plane, debugName);
        }

        internal DrawSpace Space { get; }

        internal DrawPlane Plane { get; }

        internal DrawLifetime Lifetime { get; }

        internal int ScreenOrder { get; }

        internal bool IsDisposed => disposed;

        internal string DebugName => debugName;

        /// <summary>
        /// 用户设置的可见性（公开的 DrawingSurface.Visible 只读写它）。Follow 目标不可见造成的隐藏由 followVisible 单独记录，
        /// 不改写这里；实际生效值是 visible && followVisible。
        /// </summary>
        internal bool Visible
        {
            get => visible;
            set
            {
                EnsureNotDisposed();
                visible = value;
                ApplyVisible();
            }
        }

        /// <summary>把 visible && followVisible 推给后端；只在实际生效值变化时才调用，避免跟随每帧都打到后端。</summary>
        void ApplyVisible()
        {
            bool effective = visible && followVisible;
            if (effective == backendVisible)
            {
                return;
            }
            backendVisible = effective;
            backend.SetSurfaceVisible(effective);
        }

        /// <summary>跟随结束（被释放、被替换）时调用：跟随给出的可见性复位为 true 并重新应用。</summary>
        void ResetFollowVisible()
        {
            followVisible = true;
            ApplyVisible();
        }

        internal DrawPoint Position
        {
            get => position;
            set
            {
                EnsureNotDisposed();
                position = value;
                backend.SetSurfacePosition(value);
            }
        }

        internal DrawingDebugStats.BackendStats Stats => backend.GetStats();

        internal int RebuildCount => rebuildCount;

        internal bool HasActiveFollow => activeFollow != null;

        internal DrawNode Add(Action<DrawContext> build)
        {
            EnsureNotDisposed();
            if (build == null)
            {
                throw new ArgumentNullException(nameof(build));
            }

            int id = nextNodeId++;
            DrawingNode node = backend.CreateNode(id, build);
            try
            {
                RunBuild(node);
            }
            catch (Exception)
            {
                // 构建回调抛异常：撤回刚登记的节点，不留下没有内容的残留节点。
                backend.DestroyNode(id);
                throw;
            }
            Relayout();

            return new DrawNode(this, id);
        }

        internal MapFollowHandle Follow(IMapDrawTarget target, MapFollowOptions options)
        {
            EnsureNotDisposed();
            if (Space != DrawSpace.Map)
            {
                throw new NotSupportedException("DrawingSurface.Follow is only meaningful for DrawSpace.Map surfaces.");
            }
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            activeFollow?.Dispose();
            // 旧的跟随已经结束，它给出的可见性不能一直留到新跟随的第一次 Pump 才复位。
            ResetFollowVisible();
            var runtime = new MapFollowRuntime(target, options ?? new MapFollowOptions());
            activeFollow = runtime;
            return new MapFollowHandle(this, runtime);
        }

        /// <summary>由 <see cref="MapFollowHandle.Dispose"/> 调用；只在它仍是当前生效的 Follow 时才清空。</summary>
        internal void OnFollowDisposed(MapFollowRuntime runtime)
        {
            if (ReferenceEquals(activeFollow, runtime))
            {
                activeFollow = null;
                ResetFollowVisible();
            }
        }

        internal void Pump(float deltaSeconds)
        {
            if (disposed)
            {
                return;
            }

            if (activeFollow != null)
            {
                activeFollow.Update(deltaSeconds);
                if (activeFollow.IsDisposed)
                {
                    activeFollow = null;
                    ResetFollowVisible();
                }
                else
                {
                    // 目标不可见时保留最后一次的位置；这里只写 followVisible，不碰用户设置的 visible。
                    if (activeFollow.Visible)
                    {
                        Position = activeFollow.Position;
                    }
                    followVisible = activeFollow.Visible;
                    ApplyVisible();
                }
            }
        }

        internal void OnCurrentMapChanged(m2d.Map2d current)
        {
            if (!disposed)
            {
                backend.OnCurrentMapChanged(current);
            }
        }

        internal void InvalidateAll()
        {
            EnsureNotDisposed();
            foreach (int id in backend.NodeIds)
            {
                RunBuild(backend.Node(id));
            }
        }

        internal void InvalidateNode(int id)
        {
            EnsureNotDisposed();
            RunBuild(backend.Node(id));
        }

        internal bool SetNodeImageSource(int id, int imageIndex, DrawRect sourcePixelRect)
        {
            EnsureNotDisposed();
            return backend.SetImageSource(id, imageIndex, sourcePixelRect);
        }

        internal DrawTransform GetNodeTransform(int id) => backend.Node(id).Transform;

        internal void SetNodeTransform(int id, DrawTransform value)
        {
            EnsureNotDisposed();
            backend.SetTransform(id, value);
        }

        internal float GetNodeOpacity(int id) => backend.Node(id).Opacity;

        internal void SetNodeOpacity(int id, float value)
        {
            EnsureNotDisposed();
            backend.SetOpacity(id, value);
        }

        internal bool GetNodeVisible(int id) => backend.Node(id).Visible;

        internal void SetNodeVisible(int id, bool value)
        {
            EnsureNotDisposed();
            backend.SetVisible(id, value);
            Relayout();
        }

        internal int GetNodeOrder(int id) => backend.Node(id).Order;

        internal void SetNodeOrder(int id, int value)
        {
            EnsureNotDisposed();
            backend.SetOrder(id, value);
            Relayout();
        }

        internal void RemoveNode(int id)
        {
            if (disposed || !backend.TryGetNode(id, out _))
            {
                return;
            }

            backend.DestroyNode(id);
            Relayout();
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            activeFollow?.Dispose();
            activeFollow = null;
            ResetFollowVisible();
            backend.Dispose();
        }

        void RunBuild(DrawingNode node)
        {
            var buffer = new DrawCommandBuffer();
            node.Build(buffer);
            buffer.Seal();
            IReadOnlyList<DrawOp> ops = buffer.Ops;

            // MTRX/字体只有 LoadStage == 7 才能碰；还没就绪时把这次重建的落地推迟到就绪那一帧，
            // 已经就绪时 WhenReady 会同步立即执行，行为和过去直接调用一致。
            // 推迟执行时要补一次 Relayout：Add 当时 Screen 宿主还没建，Relayout 被跳过了，不补的话这些节点的 Z 全是 0。
            // 同步执行时 synchronous 仍为 true，由调用方自己 Relayout。节点已删除或 Surface 已释放时不再重建。
            bool synchronous = true;
            CradleLoader.API.GameSessionRuntime.WhenReady(() =>
            {
                if (disposed || !backend.TryGetNode(node.Id, out DrawingNode current) || current != node)
                {
                    return;
                }
                backend.RebuildNode(node.Id, ops);
                if (!synchronous)
                {
                    Relayout();
                }
            });
            synchronous = false;
            rebuildCount++;
        }

        void Relayout() => backend.Relayout();

        void EnsureNotDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(DrawingSurface));
            }
        }
    }

    /// <summary>Screen/Map 合法 Space+Plane 组合校验；非法组合立即抛异常，不静默降级。</summary>
    internal static class DrawSpaceRules
    {
        internal static void Validate(DrawSpace space, DrawPlane plane)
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
    }
}
