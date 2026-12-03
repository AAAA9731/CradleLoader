using System.Collections.Generic;
using CradleLoader.Infra;
using UnityEngine.SceneManagement;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// 全部存活 Surface 的登记表：
    /// <list type="bullet">
    /// <item>Unity 切换场景、游戏切换当前地图时，在切换发生的那一刻按 <see cref="DrawLifetime"/> 释放到期的 Surface，
    /// 并让剩下的 Map Surface 改挂到新地图上；</item>
    /// <item>给 Screen Surface 分 z 带：每个平面一段（见 <see cref="UiDepth"/>），平面里的 Surface 按 ScreenOrder、
    /// 再按创建顺序均分，互不重叠；</item>
    /// <item>汇总调试统计。</item>
    /// </list>
    /// Surface 在构造时登记、<c>Dispose</c> 时注销，所以表里只有存活的 Surface，顺序就是创建顺序。只在主线程使用。
    /// </summary>
    internal static class DrawingSurfaceRegistry
    {
        static readonly List<DrawingSurface> surfaces = new();

        /// <summary>正在跟随目标的 Surface，每帧 <see cref="LateUpdate"/> 更新它们的锚点。</summary>
        static readonly List<DrawingSurface> following = new();
        static readonly List<(DrawingSurface Surface, int Index)> bandScratch = new();

        /// <summary>批量释放期间先不重分 z 带，结束后每个平面只分一次。</summary>
        static bool deferBandAssignment;

        static DrawingSurfaceRegistry()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            CradleLoader.API.GameMapLifecycle.CurrentMapChanged += OnCurrentMapChanged;
        }

        internal static void Register(DrawingSurface surface)
        {
            surfaces.Add(surface);
            if (surface.Space == DrawSpace.Screen)
            {
                AssignScreenBands(surface.Plane);
            }
        }

        internal static void StartFollowing(DrawingSurface surface)
        {
            if (!following.Contains(surface))
            {
                following.Add(surface);
            }
        }

        internal static void StopFollowing(DrawingSurface surface) => following.Remove(surface);

        /// <summary>由 Plugin.LateUpdate 每帧调用：各方的位置都更新完了，这时把跟随中的 Surface 对齐过去。</summary>
        internal static void LateUpdate()
        {
            for (int i = following.Count - 1; i >= 0; i--)
            {
                DrawingSurface surface = following[i];
                bool keep;
                try
                {
                    keep = surface.UpdateFollow();
                }
                catch (System.Exception ex)
                {
                    keep = false;
                    CLAPI.Errors.Report(ex, $"updating the follow target of drawing surface {surface.DebugName}");
                }

                if (!keep && i < following.Count && ReferenceEquals(following[i], surface))
                {
                    following.RemoveAt(i);
                }
            }
        }

        internal static void Unregister(DrawingSurface surface)
        {
            following.Remove(surface);
            if (surfaces.Remove(surface) && surface.Space == DrawSpace.Screen)
            {
                AssignScreenBands(surface.Plane);
            }
        }

        /// <summary>
        /// 重分 <paramref name="plane"/> 上全部没被钉住的 Screen Surface 的 z 带：ScreenOrder 小的、同 ScreenOrder 先创建的在后（z 大），
        /// 平面的 z 带按 Surface 数均分。
        /// </summary>
        internal static void AssignScreenBands(DrawPlane plane)
        {
            if (deferBandAssignment)
            {
                return;
            }

            bandScratch.Clear();
            for (int i = 0; i < surfaces.Count; i++)
            {
                DrawingSurface surface = surfaces[i];
                if (surface.Space == DrawSpace.Screen && surface.Plane == plane
                    && !((ScreenDrawingBackend)surface.Backend).DepthPinned)
                {
                    bandScratch.Add((surface, i));
                }
            }

            if (bandScratch.Count == 0)
            {
                return;
            }

            bandScratch.Sort(static (a, b) => a.Surface.ScreenOrder != b.Surface.ScreenOrder
                ? a.Surface.ScreenOrder.CompareTo(b.Surface.ScreenOrder)
                : a.Index.CompareTo(b.Index));

            float back = UiDepth.ScreenPlaneBackZ(plane);
            float depth = UiDepth.ScreenPlaneDepth / bandScratch.Count;
            for (int i = 0; i < bandScratch.Count; i++)
            {
                ((ScreenDrawingBackend)bandScratch[i].Surface.Backend).AssignDepthBand(back - depth * i, depth);
            }

            bandScratch.Clear();
        }

        internal static DrawingDebugStats GetStats()
        {
            int nodeCount = 0, vertexCount = 0, triangleCount = 0, textCount = 0, mapCallbacks = 0, rebuildCount = 0;
            foreach (DrawingSurface surface in surfaces)
            {
                IReadOnlyList<DrawNode> nodes = surface.Nodes;
                nodeCount += nodes.Count;
                for (int i = 0; i < nodes.Count; i++)
                {
                    nodes[i].Render.AddStats(ref vertexCount, ref triangleCount, ref textCount);
                }

                mapCallbacks += surface.Backend.MapCallbackCount;
                rebuildCount += surface.RebuildCount;
            }

            return new DrawingDebugStats(
                surfaces.Count, nodeCount, vertexCount, triangleCount, textCount, mapCallbacks, rebuildCount);
        }

        static void OnActiveSceneChanged(Scene previous, Scene next) => DisposeWhere(DrawLifetime.Scene);

        /// <summary>由地图生命周期钩子在游戏切换当前地图时同步调用。</summary>
        static void OnCurrentMapChanged(m2d.Map2d previous, m2d.Map2d current)
        {
            DisposeWhere(DrawLifetime.Map);
            foreach (DrawingSurface surface in surfaces.ToArray())
            {
                surface.OnCurrentMapChanged(current);
            }
        }

        /// <summary>释放会从表里注销自己，所以遍历快照。</summary>
        static void DisposeWhere(DrawLifetime lifetime)
        {
            deferBandAssignment = true;
            try
            {
                foreach (DrawingSurface surface in surfaces.ToArray())
                {
                    if (surface.Lifetime == lifetime)
                    {
                        surface.Dispose();
                    }
                }
            }
            finally
            {
                deferBandAssignment = false;
                AssignScreenBands(DrawPlane.Background);
                AssignScreenBands(DrawPlane.Hud);
                AssignScreenBands(DrawPlane.Overlay);
            }
        }
    }
}
