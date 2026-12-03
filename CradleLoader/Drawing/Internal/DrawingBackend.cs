namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// 一个 <see cref="DrawingSurface"/> 直接持有的后端：Screen 是 <see cref="ScreenDrawingBackend"/>，Map 是 <see cref="MapDrawingBackend"/>。
    /// 节点表、绘制顺序与运行状态都在 Surface/<see cref="DrawNode"/> 上，后端只负责建节点对象（<see cref="RenderNode"/> 的子类）、
    /// 把 Surface 级的变化落到管线上，以及释放自己的宿主对象。
    /// </summary>
    internal abstract class DrawingBackend
    {
        protected DrawingBackend(DrawingSurface surface)
        {
            Surface = surface;
        }

        protected DrawingSurface Surface { get; }

        /// <summary>当前挂着的原版地图绘制回调数量，供调试统计。</summary>
        internal virtual int MapCallbackCount => 0;

        internal abstract RenderNode CreateNode(DrawNode owner);

        /// <summary><see cref="DrawingSurface.DrawOrder"/> 或节点显隐变化之后调用。</summary>
        internal virtual void Relayout() { }

        internal virtual void OnSurfacePositionChanged() { }

        internal virtual void OnSurfaceVisibleChanged() { }

        /// <summary>游戏切换当前地图时由 <see cref="DrawingSurfaceRegistry"/> 调用；Screen 不关心，Map 改挂到新地图上。</summary>
        internal virtual void OnCurrentMapChanged(m2d.Map2d current) { }

        /// <summary>Surface 释放时、在它的节点全部 <see cref="RenderNode.Release"/> 之后调用一次。</summary>
        internal abstract void Dispose();
    }
}
