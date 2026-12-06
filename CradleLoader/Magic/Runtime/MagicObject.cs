using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Drawing;
using CradleLoader.Res;
using UnityEngine;
using XX;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 地图坐标下的对象，带位置、旋转、缩放，以及挂载的图片和精灵表动画，归当前施法所有。施法结束（Task 完成、取消或抛异常）时
    /// 自动释放，作者可以提前 <see cref="Dispose"/>。绘制的 Surface 生命周期为 Map，切图时即使漏了释放也不残留。
    /// </summary>
    public sealed class MagicObject : IDisposable, IMapDrawTarget
    {
        private readonly Assembly owner;
        private readonly List<MagicVisualHandle> attachments = new List<MagicVisualHandle>();
        private readonly string debugName;

        private DrawingSurface surface;
        private Vector2 position;
        private float rotation;
        private float scale = 1f;
        private bool active = true;
        private bool disposed;

        internal MagicObject(Assembly owner, string debugName)
        {
            this.owner = owner;
            this.debugName = debugName;
        }

        /// <summary>调用过 <see cref="Dispose"/> 后为 true。</summary>
        public bool IsDisposed => disposed;

        /// <summary>地图坐标。</summary>
        public Vector2 Position
        {
            get => position;
            set
            {
                position = value;
                DrawingSurface live = LiveSurface;
                if (live != null)
                {
                    live.Position = new DrawPoint(value.x, value.y);
                }
            }
        }

        /// <summary>
        /// 每帧位移（格/帧）。中间层不会自动应用它，需要匀速运动时调 <see cref="Advance"/>。
        /// </summary>
        public Vector2 Velocity { get; set; }

        /// <summary>弧度。</summary>
        public float Rotation
        {
            get => rotation;
            set
            {
                rotation = value;
                ApplyTransforms();
            }
        }

        /// <summary>等比缩放。</summary>
        public float Scale
        {
            get => scale;
            set
            {
                scale = value;
                ApplyTransforms();
            }
        }

        /// <summary>关掉后整个对象停止绘制，挂载项与资源租约保留。</summary>
        public bool Active
        {
            get => active;
            set
            {
                active = value;
                DrawingSurface live = LiveSurface;
                if (live != null)
                {
                    live.Visible = value;
                }
            }
        }

        /// <summary>按 <see cref="Velocity"/> 推进一个 Tick 的位移。clock 为 null 时不动。</summary>
        public void Advance(MagicClock clock)
        {
            if (clock != null)
            {
                Position = Position + Velocity * clock.DeltaFrames;
            }
        }

        /// <summary>
        /// 挂一张静态图片。<paramref name="resourceId"/> 的写法见 <see cref="MagicResourceId"/>。
        /// 对象已释放时抛 <see cref="ObjectDisposedException"/>；图片加载失败时抛 <see cref="MagicResourceException"/>。
        /// </summary>
        public MagicImageHandle AttachImage(string resourceId)
        {
            ThrowIfDisposed();

            IResourceLease<Texture2D> lease = MagicResourceId.LoadTexture(resourceId, owner);
            MagicImageHandle handle;
            try
            {
                handle = new MagicImageHandle(this, lease);
            }
            catch
            {
                lease.Dispose();
                throw;
            }

            BindToSurface(handle, handle.Draw);
            attachments.Add(handle);
            return handle;
        }

        /// <summary>挂一张 <see cref="MImage"/>（如 <c>[CLResource]</c> 标注的字段）。图片的生命周期归那个字段所有，句柄释放时不释放它。</summary>
        public MagicImageHandle AttachImage(MImage image)
        {
            ThrowIfDisposed();

            var handle = new MagicImageHandle(this, image);
            BindToSurface(handle, handle.Draw);
            attachments.Add(handle);
            return handle;
        }

        /// <summary>挂一个已登记的精灵表动画，见 <see cref="MagicAPI.RegisterAnimation"/>。未登记时抛 <see cref="MagicResourceException"/>。</summary>
        public MagicAnimationHandle AttachAnimation(string animationId)
        {
            ThrowIfDisposed();

            MagicAnimationSpec spec = MagicAnimations.Require(animationId);
            IResourceLease<Texture2D> lease = MagicResourceId.LoadTexture(spec.TextureResourceId, owner);
            MagicAnimationHandle handle;
            try
            {
                handle = new MagicAnimationHandle(this, spec, lease);
            }
            catch
            {
                lease.Dispose();
                throw;
            }

            BindToSurface(handle, handle.Draw);
            attachments.Add(handle);
            return handle;
        }

        // ── Drawing 跟随协议 ────────────────

        /// <summary>
        /// 供地图 Drawing 跟随这个对象。显式实现，作者读坐标用 <see cref="Position"/>。
        /// 已 <see cref="Dispose"/> 时返回 false，让跟随方得知目标失效。<see cref="Active"/> 关闭只影响绘制，不影响这里的返回值。
        /// </summary>
        bool IMapDrawTarget.TryGetMapPosition(out DrawPoint position)
        {
            if (disposed)
            {
                position = default;
                return false;
            }

            position = new DrawPoint(this.position.x, this.position.y);
            return true;
        }

        internal void Tick(MagicClock clock)
        {
            // 倒序遍历：挂载件在 Tick 中被 Dispose 并从列表移除时，不会跳过后面的项。
            for (int i = attachments.Count - 1; i >= 0; i--)
            {
                attachments[i].Tick(clock);
            }
        }

        internal void Detach(MagicVisualHandle handle) => attachments.Remove(handle);

        /// <summary>释放对象和全部挂载件。可重复调用，魔法结束时会自动调用。</summary>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;

            // 句柄的 Dispose 会调用 Detach 改动列表，所以先拷一份再逐个释放。
            MagicVisualHandle[] snapshot = attachments.ToArray();
            attachments.Clear();
            foreach (MagicVisualHandle handle in snapshot)
            {
                handle.Dispose();
            }

            surface?.Dispose();
            surface = null;
        }

        /// <summary>
        /// 还能用的 Surface。Surface 的生命周期是 <see cref="DrawLifetime.Map"/>，换图时 Drawing 会先把它释放掉
        /// （此时魔法可能还在取消泵里收尾），释放后的 Surface 按 Drawing 的约定一碰就抛异常，所以这里当作没有。
        /// </summary>
        private DrawingSurface LiveSurface => surface != null && !surface.IsDisposed ? surface : null;

        /// <summary>给挂载件建节点。Surface 已被换图释放时不建，句柄保持未绑定，之后对它的操作都静默跳过。</summary>
        private void BindToSurface(MagicVisualHandle handle, Action<DrawContext> draw)
        {
            DrawingSurface target = EnsureSurface();
            if (target != null)
            {
                handle.Bind(target.Add(draw));
            }
        }

        private DrawingSurface EnsureSurface()
        {
            if (surface != null)
            {
                return surface.IsDisposed ? null : surface;
            }

            surface = DrawingAPI.CreateSurface(new DrawingSurfaceOptions
            {
                Space = DrawSpace.Map,
                Plane = DrawPlane.WorldActors,
                Lifetime = DrawLifetime.Map,
                DebugName = debugName,
            });
            surface.Position = new DrawPoint(position.x, position.y);
            surface.Visible = active;
            return surface;
        }

        private void ApplyTransforms()
        {
            foreach (MagicVisualHandle handle in attachments)
            {
                handle.ApplyTransform();
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(MagicObject));
            }
        }
    }
}
