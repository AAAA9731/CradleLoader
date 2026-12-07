namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// The backend a <see cref="DrawingSurface"/> holds directly: <see cref="ScreenDrawingBackend"/> for Screen, <see cref="MapDrawingBackend"/> for Map.
    /// The node table, draw order and runtime state live on the Surface/<see cref="DrawNode"/>; the backend only creates node objects (subclasses of <see cref="RenderNode"/>),
    /// applies Surface-level changes to the pipeline, and releases its own host objects.
    /// </summary>
    internal abstract class DrawingBackend
    {
        protected DrawingBackend(DrawingSurface surface)
        {
            Surface = surface;
        }

        protected DrawingSurface Surface { get; }

        /// <summary>Number of vanilla map draw callbacks currently attached, for debug statistics.</summary>
        internal virtual int MapCallbackCount => 0;

        internal abstract RenderNode CreateNode(DrawNode owner);

        /// <summary>Called after <see cref="DrawingSurface.DrawOrder"/> or node visibility changes.</summary>
        internal virtual void Relayout() { }

        internal virtual void OnSurfacePositionChanged() { }

        internal virtual void OnSurfaceVisibleChanged() { }

        /// <summary>Called by <see cref="DrawingSurfaceRegistry"/> when the game changes the current map; Screen ignores it, Map reattaches to the new map.</summary>
        internal virtual void OnCurrentMapChanged(m2d.Map2d current) { }

        /// <summary>Called once when the Surface is released, after all its nodes have been <see cref="RenderNode.Release"/>d.</summary>
        internal abstract void Dispose();
    }
}
