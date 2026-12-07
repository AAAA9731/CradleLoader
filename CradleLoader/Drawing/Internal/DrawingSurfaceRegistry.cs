using System.Collections.Generic;
using CradleLoader.Infra;
using UnityEngine.SceneManagement;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Registry of all live Surfaces:
    /// <list type="bullet">
    /// <item>at the moment Unity changes scene or the game changes the current map, releases Surfaces due per <see cref="DrawLifetime"/>
    /// and reattaches the remaining Map Surfaces to the new map;</item>
    /// <item>assigns z bands to Screen Surfaces: one range per plane (see <see cref="UiDepth"/>), split evenly among the plane's Surfaces by ScreenOrder,
    /// then creation order, without overlap;</item>
    /// <item>aggregates debug statistics.</item>
    /// </list>
    /// Surfaces register on construction and unregister on <c>Dispose</c>, so the table holds only live Surfaces, in creation order. Main thread only.
    /// </summary>
    internal static class DrawingSurfaceRegistry
    {
        static readonly List<DrawingSurface> surfaces = new();

        /// <summary>Surfaces following a target; their anchors are updated every frame in <see cref="LateUpdate"/>.</summary>
        static readonly List<DrawingSurface> following = new();
        static readonly List<(DrawingSurface Surface, int Index)> bandScratch = new();

        /// <summary>During batch release z bands are not reassigned; afterwards each plane is assigned once.</summary>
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

        /// <summary>Called every frame by Plugin.LateUpdate: once everyone has updated positions, aligns following Surfaces to their targets.</summary>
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
        /// Reassigns z bands of all unpinned Screen Surfaces on <paramref name="plane"/>: lower ScreenOrder, and for equal ScreenOrder earlier creation, goes further back (larger z);
        /// the plane's z band is split evenly by Surface count.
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

        /// <summary>Called synchronously by the map lifecycle hook when the game changes the current map.</summary>
        static void OnCurrentMapChanged(m2d.Map2d previous, m2d.Map2d current)
        {
            DisposeWhere(DrawLifetime.Map);
            foreach (DrawingSurface surface in surfaces.ToArray())
            {
                surface.OnCurrentMapChanged(current);
            }
        }

        /// <summary>Releasing unregisters itself from the table, so iterate over a snapshot.</summary>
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
