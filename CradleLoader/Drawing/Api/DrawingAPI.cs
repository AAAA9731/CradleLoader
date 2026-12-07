using System;

namespace CradleLoader.Drawing
{
    /// <summary>Public entry point of Drawing: creates Surfaces, measures text, and exposes read-only debug statistics.</summary>
    public static class DrawingAPI
    {
        /// <summary>Creates a Surface from <paramref name="options"/>; <c>Dispose()</c> it when done (or let <see cref="DrawingSurfaceOptions.Lifetime"/> release it automatically).</summary>
        public static DrawingSurface CreateSurface(DrawingSurfaceOptions options)
            => new DrawingSurface(options ?? throw new ArgumentNullException(nameof(options)));

        /// <summary>Measures the laid-out width and height of text with <paramref name="style"/>, in pixels. <paramref name="text"/> must be already-evaluated literal text; returns 0×0 when empty. Throws <see cref="InvalidOperationException"/> before game assets are ready.</summary>
        public static TextMeasurement MeasureText(string text, TextStyle style)
        {
            if (style == null)
            {
                throw new ArgumentNullException(nameof(style));
            }

            if (string.IsNullOrEmpty(text))
            {
                return default;
            }

            return Internal.TextMeasurementService.Measure(text, style);
        }

        /// <summary>Debug statistics of all live Surfaces; each read builds a fresh snapshot.</summary>
        public static DrawingDebugStats DebugStats => Internal.DrawingSurfaceRegistry.GetStats();
    }

    /// <summary>
    /// Snapshot of aggregated debug statistics for all live Surfaces, as of the moment it is taken.
    /// </summary>
    public readonly struct DrawingDebugStats
    {
        internal DrawingDebugStats(
            int surfaceCount, int nodeCount, int vertexCount, int triangleCount,
            int textCount, int mapCallbackCount, int rebuildCount)
        {
            SurfaceCount = surfaceCount;
            NodeCount = nodeCount;
            VertexCount = vertexCount;
            TriangleCount = triangleCount;
            TextCount = textCount;
            MapCallbackCount = mapCallbackCount;
            RebuildCount = rebuildCount;
        }

        /// <summary>Number of live (unreleased) Surfaces.</summary>
        public int SurfaceCount { get; }

        /// <summary>Total live nodes, including hidden ones.</summary>
        public int NodeCount { get; }

        /// <summary>Total vertices baked from paths and images, excluding text, including hidden nodes.</summary>
        public int VertexCount { get; }

        /// <summary>Total triangles baked from paths and images, excluding text, including hidden nodes.</summary>
        public int TriangleCount { get; }

        /// <summary>Total text runs in all nodes; each <c>DrawText</c> counts as one.</summary>
        public int TextCount { get; }

        /// <summary>Number of live Map <c>M2DrawBinder</c> callbacks (setEDC/setED/setEDT combined).</summary>
        public int MapCallbackCount { get; }

        /// <summary>
        /// Sum of node builds run by live Surfaces since creation: both the first build in <c>DrawingSurface.Add</c> and every rebuild from
        /// <c>DrawNode.Invalidate</c>/<c>DrawingSurface.Invalidate</c> count; a released Surface's count is no longer included.
        /// </summary>
        public int RebuildCount { get; }
    }
}
