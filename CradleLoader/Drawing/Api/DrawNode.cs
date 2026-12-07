using System;
using CradleLoader.Drawing.Internal;

namespace CradleLoader.Drawing
{
    /// <summary>
    /// 一次 <c>DrawingSurface.Add(...)</c> 得到的节点。节点首次构建或 <see cref="Invalidate"/> 时才
    /// 重新跑一次构建回调、重做几何/字形缓存；<see cref="Transform"/>/<see cref="Opacity"/>/
    /// <see cref="Visible"/>/<see cref="Order"/> 与 <see cref="SetImageSource"/> 只更新运行状态，不触发重建。
    /// 节点自己 <see cref="Dispose"/> 或所属 Surface 被释放（手动或按 <see cref="DrawLifetime"/> 自动）之后，
    /// 除 <see cref="Dispose"/>/<see cref="IsDisposed"/> 外的成员都抛 <see cref="ObjectDisposedException"/>。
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

        /// <summary>节点自己已释放，或所属 Surface 已释放。</summary>
        public bool IsDisposed => disposed || surface.IsDisposed;

        /// <summary>节点的本地变换（像素），相对 Surface 的锚点。</summary>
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

        /// <summary>[0, 1] 的不透明度，与节点里每条命令自己颜色的透明度相乘（路径、图片、文本都一样）。</summary>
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

        /// <summary>节点是否显示，默认 <c>true</c>。</summary>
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

        /// <summary>同一 Surface 内的绘制顺序，越大越晚画（越靠上）；相同时先添加的先画。</summary>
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

        /// <summary>重新跑一次构建回调，重做这个节点的几何/字形缓存。</summary>
        public void Invalidate()
        {
            EnsureUsable();
            surface.Rebuild(this);
        }

        /// <summary>
        /// 只换这个节点里一张图片的取样矩形（贴图像素，含义同 <see cref="DrawImageStyle.SourcePixelRect"/>），不重跑构建回调，
        /// 适合精灵表逐帧换画面。图片按构建回调里 <c>DrawImage</c> 的调用顺序从 0 编号。
        /// 节点还没构建出内容（游戏资源就绪前构建会推迟）或没有这一张图片时返回 <c>false</c>，这时改用 <see cref="Invalidate"/>。
        /// 之后再 <see cref="Invalidate"/> 时，以构建回调画出来的为准。
        /// </summary>
        public bool SetImageSource(int imageIndex, DrawRect sourcePixelRect)
        {
            EnsureUsable();
            return Render.SetImageSource(imageIndex, sourcePixelRect);
        }

        /// <summary>移除并释放这个节点。可重复调用；所属 Surface 已释放时什么都不做。</summary>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            surface.RemoveNode(this);
        }

        /// <summary>在 Surface 内的添加序号：同 <see cref="Order"/> 时按它排，保证顺序稳定。</summary>
        internal int Sequence { get; }

        internal Action<DrawContext> Build { get; }

        /// <summary>后端各自的节点对象：烘焙出的几何、文字与图片，以及它们在管线侧的对象。</summary>
        internal RenderNode Render { get; }

        /// <summary>最近一次发起的构建；推迟落地的构建以它判断自己是不是已经过时。</summary>
        internal int BuildVersion;

        // 后端读运行状态用，不做释放检查：后端只会在节点还活着时读。
        internal DrawTransform CurrentTransform => transform;

        internal float CurrentOpacity => opacity;

        internal bool CurrentVisible => visible;

        internal int CurrentOrder => order;

        /// <summary>构建回调在 Add 里抛异常、节点被撤回时调用：只标记，不再经过 Surface。</summary>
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
