using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// 全部 Surface 的注册表：每帧推进 Follow；Unity 切换场景、游戏切换当前地图时，在切换发生的那一刻
    /// 按 <see cref="DrawLifetime"/> 释放到期的 Surface，并让剩下的 Map Surface 改挂到新地图上。
    /// 由 <c>Plugin</c> 驱动，见 <see cref="Update"/>/<see cref="Shutdown"/>。
    /// </summary>
    internal static class DrawingRuntime
    {
        static readonly List<DrawingSurfaceRuntime> surfaces = new();

        static DrawingRuntime()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            CradleLoader.API.GameMapLifecycle.CurrentMapChanged += OnCurrentMapChanged;
        }

        internal static void Register(DrawingSurfaceRuntime surface) => surfaces.Add(surface);

        internal static void Update()
        {
            float deltaSeconds = Time.deltaTime;
            for (int i = surfaces.Count - 1; i >= 0; i--)
            {
                DrawingSurfaceRuntime surface = surfaces[i];
                if (surface.IsDisposed)
                {
                    surfaces.RemoveAt(i);
                    continue;
                }

                // 单个 Surface 抛异常只上报，不能让后面的 Surface 本帧也跟着停摆。
                try
                {
                    surface.Pump(deltaSeconds);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"Drawing surface pump {surface.DebugName}", typeof(DrawingRuntime).Assembly);
                }
            }
        }

        internal static void Shutdown()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            CradleLoader.API.GameMapLifecycle.CurrentMapChanged -= OnCurrentMapChanged;

            for (int i = surfaces.Count - 1; i >= 0; i--)
            {
                surfaces[i].Dispose();
            }
            surfaces.Clear();
        }

        internal static DrawingDebugStats GetStats()
        {
            int nodeCount = 0, vertexCount = 0, triangleCount = 0, textCount = 0, mapCallbacks = 0, rebuildCount = 0, activeFollow = 0;
            int liveSurfaces = 0;
            foreach (DrawingSurfaceRuntime surface in surfaces)
            {
                if (surface.IsDisposed)
                {
                    continue;
                }
                liveSurfaces++;
                DrawingDebugStats.BackendStats stats = surface.Stats;
                nodeCount += stats.NodeCount;
                vertexCount += stats.VertexCount;
                triangleCount += stats.TriangleCount;
                textCount += stats.TextCount;
                mapCallbacks += stats.MapCallbacks;
                rebuildCount += surface.RebuildCount;
                if (surface.HasActiveFollow)
                {
                    activeFollow++;
                }
            }

            return new DrawingDebugStats(liveSurfaces, nodeCount, vertexCount, triangleCount, textCount, mapCallbacks, rebuildCount, activeFollow);
        }

        static void OnActiveSceneChanged(Scene previous, Scene next) => DisposeWhere(DrawLifetime.Scene);

        /// <summary>由地图生命周期钩子在游戏切换当前地图时同步调用。</summary>
        static void OnCurrentMapChanged(m2d.Map2d previous, m2d.Map2d current)
        {
            DisposeWhere(DrawLifetime.Map);
            for (int i = surfaces.Count - 1; i >= 0; i--)
            {
                if (!surfaces[i].IsDisposed)
                {
                    surfaces[i].OnCurrentMapChanged(current);
                }
            }
        }

        static void DisposeWhere(DrawLifetime lifetime)
        {
            for (int i = surfaces.Count - 1; i >= 0; i--)
            {
                if (surfaces[i].Lifetime == lifetime)
                {
                    surfaces[i].Dispose();
                    surfaces.RemoveAt(i);
                }
            }
        }
    }
}
