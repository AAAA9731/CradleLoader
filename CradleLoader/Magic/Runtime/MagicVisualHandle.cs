using System;
using CradleLoader.Drawing;
using UnityEngine;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// <see cref="MagicObject"/> 挂载件（图片、精灵表动画）的公共基类。句柄归当前施法所有，Task 结束时统一释放，也可以提前 <see cref="Dispose"/>。
    /// <see cref="Dispose"/> 幂等，取消后仍可调用，方便 <c>finally</c> 里清理。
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

        /// <summary>已释放后为 true。</summary>
        public bool IsDisposed => owner == null;

        /// <summary>相对所属对象原点的偏移（像素，Y 向上）。</summary>
        public Vector2 Offset
        {
            get => offset;
            set
            {
                offset = value;
                ApplyTransform();
            }
        }

        /// <summary>不透明度。</summary>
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

        /// <summary>是否可见。</summary>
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

        /// <summary>同一对象内的绘制顺序，数值大的画在上面。</summary>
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

        /// <summary>还能用的节点。换图时 Drawing 会连同 Surface 一起释放节点，之后按没有节点处理，避免抛 ObjectDisposedException。</summary>
        internal DrawNode Node => node != null && !node.IsDisposed ? node : null;

        /// <summary>本件自己在 X 方向的缩放因子，与所属对象的缩放相乘。图片用它做水平翻转。</summary>
        internal virtual float LocalScaleX => 1f;

        internal void Bind(DrawNode created)
        {
            node = created;
            node.Opacity = opacity;
            node.Visible = visible;
            node.Order = order;
            ApplyTransform();
        }

        /// <summary>把所属对象的旋转和缩放，连同本件自己的偏移，一起写进节点变换。</summary>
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

        /// <summary>每 Tick 推进一次；静态图片什么都不做，动画在这里走帧。</summary>
        internal virtual void Tick(MagicClock clock) { }

        /// <summary>释放非绘制资源（纹理租约等）。</summary>
        internal virtual void ReleaseResources() { }

        /// <summary>释放这个挂载件，从所属对象的列表中移除。可重复调用。</summary>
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
