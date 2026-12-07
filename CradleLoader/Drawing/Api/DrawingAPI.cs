using System;

namespace CradleLoader.Drawing
{
    /// <summary>Drawing 的公共入口：创建 Surface、量文本，以及只读的调试统计。</summary>
    public static class DrawingAPI
    {
        /// <summary>按 <paramref name="options"/> 创建一个 Surface，用完要 <c>Dispose()</c>（或交给 <see cref="DrawingSurfaceOptions.Lifetime"/> 自动释放）。</summary>
        public static DrawingSurface CreateSurface(DrawingSurfaceOptions options)
            => new DrawingSurface(options ?? throw new ArgumentNullException(nameof(options)));

        /// <summary>按 <paramref name="style"/> 量一段文本排版后的宽高，单位像素。<paramref name="text"/> 必须是已求值的字面量文本，为空时返回 0×0。游戏资源尚未就绪时抛 <see cref="InvalidOperationException"/>。</summary>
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

        /// <summary>当前所有存活 Surface 的调试统计，每次读取都重新汇总一份快照。</summary>
        public static DrawingDebugStats DebugStats => Internal.DrawingSurfaceRegistry.GetStats();
    }

    /// <summary>
    /// 全部存活 Surface 的聚合调试统计快照，取快照那一刻的值。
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

        /// <summary>存活（未释放）的 Surface 数。</summary>
        public int SurfaceCount { get; }

        /// <summary>存活节点总数，含隐藏节点。</summary>
        public int NodeCount { get; }

        /// <summary>路径和图片烘焙出的顶点总数，不含文本，含隐藏节点。</summary>
        public int VertexCount { get; }

        /// <summary>路径和图片烘焙出的三角形总数，不含文本，含隐藏节点。</summary>
        public int TriangleCount { get; }

        /// <summary>所有节点里文本段的总数，每次 <c>DrawText</c> 算一段。</summary>
        public int TextCount { get; }

        /// <summary>当前存活的 Map <c>M2DrawBinder</c> 回调数量（setEDC/setED/setEDT 合计）。</summary>
        public int MapCallbackCount { get; }

        /// <summary>
        /// 存活 Surface 自创建以来跑过的节点构建次数之和：<c>DrawingSurface.Add</c> 的首次构建与每次
        /// <c>DrawNode.Invalidate</c>/<c>DrawingSurface.Invalidate</c> 的重建都算；Surface 释放后它的次数不再计入。
        /// </summary>
        public int RebuildCount { get; }
    }
}
