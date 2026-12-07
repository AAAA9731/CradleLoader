using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Flattening and triangulation for <see cref="DrawContext.DrawPath"/>: flattens the Move/Line/Quadratic/Cubic/Close command stream
    /// into polyline subpaths, then feeds the fill (with holes) and stroke paths. Curves use adaptive subdivision (de Casteljau + flatness test),
    /// not a fixed segment count. Runs only when a node is rebuilt; the result is baked into the node's source geometry.
    /// </summary>
    /// <remarks>
    /// Fill tells outer contours from holes by the parity of containment depth; each hole is bridged into its immediate outer contour before ear-clipping triangulation.
    /// Coordinates and line widths are pixels, converted by MeshDrawer using ppu (polygon vertices via PosD, segments via Line).
    /// </remarks>
    internal static class PathGeometry
    {
        const float FlattenToleranceUnits = 0.5f;
        const int MaxSubdivisionDepth = 10;

        /// <summary>Bakes one path command into <paramref name="target"/>: fill first, then stroke, with colors baked into vertices.</summary>
        internal static void Bake(MeshDrawer target, DrawOp op)
        {
            List<List<DrawPoint>> subpaths = Flatten(op.PathCommands);
            if (op.Fill.HasValue)
            {
                target.Col = C32.d2c(op.Fill.Value.ColorArgb);
                Fill(target, subpaths);
            }

            if (op.Stroke.HasValue)
            {
                target.Col = C32.d2c(op.Stroke.Value.ColorArgb);
                Stroke(target, subpaths, op.Stroke.Value.Thickness);
            }
        }

        // -- Flattening ------------------------------------------

        internal static List<List<DrawPoint>> Flatten(IReadOnlyList<DrawPathCommand> commands)
        {
            var subpaths = new List<List<DrawPoint>>();
            List<DrawPoint> current = null;
            DrawPoint cursor = default;
            DrawPoint subpathStart = default;

            foreach (DrawPathCommand cmd in commands)
            {
                switch (cmd.Verb)
                {
                    case DrawPathVerb.Move:
                        current = new List<DrawPoint> { cmd.P0 };
                        subpaths.Add(current);
                        cursor = cmd.P0;
                        subpathStart = cmd.P0;
                        break;

                    case DrawPathVerb.Line:
                        EnsureCurrent(ref current, subpaths, cursor, ref subpathStart);
                        current.Add(cmd.P0);
                        cursor = cmd.P0;
                        break;

                    case DrawPathVerb.Quadratic:
                        EnsureCurrent(ref current, subpaths, cursor, ref subpathStart);
                        FlattenQuadratic(current, cursor, cmd.P0, cmd.P1, 0);
                        cursor = cmd.P1;
                        break;

                    case DrawPathVerb.Cubic:
                        EnsureCurrent(ref current, subpaths, cursor, ref subpathStart);
                        FlattenCubic(current, cursor, cmd.P0, cmd.P1, cmd.P2, 0);
                        cursor = cmd.P2;
                        break;

                    case DrawPathVerb.Close:
                        if (current != null && current.Count > 0)
                        {
                            current.Add(subpathStart);
                            cursor = subpathStart;
                        }
                        break;
                }
            }

            return subpaths;
        }

        /// <summary>Drawing a line/curve without a prior <see cref="DrawPath.MoveTo"/> starts a new subpath at the current cursor position instead of throwing.</summary>
        static void EnsureCurrent(ref List<DrawPoint> current, List<List<DrawPoint>> subpaths, DrawPoint cursor, ref DrawPoint subpathStart)
        {
            if (current != null)
            {
                return;
            }

            current = new List<DrawPoint> { cursor };
            subpaths.Add(current);
            subpathStart = cursor;
        }

        static void FlattenQuadratic(List<DrawPoint> outPoints, DrawPoint p0, DrawPoint control, DrawPoint p1, int depth)
        {
            if (depth >= MaxSubdivisionDepth || DistancePointToSegment(control, p0, p1) <= FlattenToleranceUnits)
            {
                outPoints.Add(p1);
                return;
            }

            DrawPoint p01 = Mid(p0, control);
            DrawPoint p12 = Mid(control, p1);
            DrawPoint p012 = Mid(p01, p12);
            FlattenQuadratic(outPoints, p0, p01, p012, depth + 1);
            FlattenQuadratic(outPoints, p012, p12, p1, depth + 1);
        }

        static void FlattenCubic(List<DrawPoint> outPoints, DrawPoint p0, DrawPoint c0, DrawPoint c1, DrawPoint p1, int depth)
        {
            if (depth >= MaxSubdivisionDepth
                || (DistancePointToSegment(c0, p0, p1) <= FlattenToleranceUnits
                    && DistancePointToSegment(c1, p0, p1) <= FlattenToleranceUnits))
            {
                outPoints.Add(p1);
                return;
            }

            DrawPoint p01 = Mid(p0, c0);
            DrawPoint p12 = Mid(c0, c1);
            DrawPoint p23 = Mid(c1, p1);
            DrawPoint p012 = Mid(p01, p12);
            DrawPoint p123 = Mid(p12, p23);
            DrawPoint p0123 = Mid(p012, p123);
            FlattenCubic(outPoints, p0, p01, p012, p0123, depth + 1);
            FlattenCubic(outPoints, p0123, p123, p23, p1, depth + 1);
        }

        static DrawPoint Mid(DrawPoint a, DrawPoint b) => new((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);

        static float DistancePointToSegment(DrawPoint p, DrawPoint a, DrawPoint b)
        {
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            float lengthSq = dx * dx + dy * dy;
            if (lengthSq <= 1e-9f)
            {
                return Vector2.Distance(new Vector2(p.X, p.Y), new Vector2(a.X, a.Y));
            }

            float t = Mathf.Clamp01(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSq);
            float projX = a.X + t * dx;
            float projY = a.Y + t * dy;
            return Vector2.Distance(new Vector2(p.X, p.Y), new Vector2(projX, projY));
        }

        // -- Fill: split outer contours/holes by parity of containment depth; holes are keyhole-bridged into their immediate outer contour --

        internal static void Fill(MeshDrawer target, List<List<DrawPoint>> subpaths)
        {
            var polygons = new List<List<DrawPoint>>();
            foreach (List<DrawPoint> subpath in subpaths)
            {
                List<DrawPoint> polygon = CleanContour(subpath);
                if (polygon.Count >= 3)
                {
                    polygons.Add(polygon);
                }
            }
            if (polygons.Count == 0)
            {
                return;
            }

            var samples = new DrawPoint[polygons.Count];
            for (int i = 0; i < polygons.Count; i++)
            {
                samples[i] = polygons[i][0];
            }

            var containerCount = new int[polygons.Count];
            for (int i = 0; i < polygons.Count; i++)
            {
                for (int k = 0; k < polygons.Count; k++)
                {
                    if (k != i && PointInPolygon(samples[i], polygons[k]))
                    {
                        containerCount[i]++;
                    }
                }
            }

            var directParent = new int[polygons.Count];
            for (int i = 0; i < polygons.Count; i++)
            {
                directParent[i] = -1;
                if (containerCount[i] % 2 == 0)
                {
                    continue; // only holes (odd depth) need to claim an immediate outer contour
                }

                for (int k = 0; k < polygons.Count; k++)
                {
                    if (k != i && containerCount[k] == containerCount[i] - 1 && PointInPolygon(samples[i], polygons[k]))
                    {
                        directParent[i] = k;
                        break;
                    }
                }
            }

            for (int i = 0; i < polygons.Count; i++)
            {
                if (containerCount[i] % 2 != 0)
                {
                    continue; // only even depths (including 0) are outer contours, each filled independently
                }

                List<DrawPoint> merged = NormalizeWinding(polygons[i], ccw: true);
                for (int j = 0; j < polygons.Count; j++)
                {
                    if (directParent[j] == i)
                    {
                        merged = BridgeHole(merged, NormalizeWinding(polygons[j], ccw: false));
                    }
                }
                FillPolygon(target, merged);
            }
        }

        static List<DrawPoint> NormalizeWinding(List<DrawPoint> polygon, bool ccw)
        {
            bool isCcw = SignedArea(polygon) >= 0f;
            if (isCcw == ccw)
            {
                return new List<DrawPoint>(polygon);
            }

            var reversed = new List<DrawPoint>(polygon);
            reversed.Reverse();
            return reversed;
        }

        /// <summary>Classic keyhole join: stitches the hole's vertex ring into the outer contour, producing a simple polygon ear clipping can take directly.</summary>
        static List<DrawPoint> BridgeHole(List<DrawPoint> outer, List<DrawPoint> hole)
        {
            int holeStart = IndexOfRightmost(hole);
            DrawPoint bridgeFromHole = hole[holeStart];
            int outerIndex = FindBridgeOuterIndex(outer, bridgeFromHole);

            var result = new List<DrawPoint>(outer.Count + hole.Count + 2);
            for (int k = 0; k <= outerIndex; k++)
            {
                result.Add(outer[k]);
            }
            for (int k = 0; k < hole.Count; k++)
            {
                result.Add(hole[(holeStart + k) % hole.Count]);
            }
            result.Add(bridgeFromHole);
            for (int k = outerIndex; k < outer.Count; k++)
            {
                result.Add(outer[k]);
            }
            return result;
        }

        static int IndexOfRightmost(List<DrawPoint> polygon)
        {
            int best = 0;
            for (int i = 1; i < polygon.Count; i++)
            {
                DrawPoint c = polygon[i];
                DrawPoint b = polygon[best];
                if (c.X > b.X || (c.X == b.X && c.Y > b.Y))
                {
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Picks a vertex the hole can connect to directly without the bridge crossing the outer contour's own edges; falls back to the nearest one if none is found.</summary>
        static int FindBridgeOuterIndex(List<DrawPoint> outer, DrawPoint from)
        {
            int fallback = 0;
            float fallbackDistSq = float.MaxValue;
            int best = -1;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < outer.Count; i++)
            {
                DrawPoint candidate = outer[i];
                float distSq = DistanceSq(from, candidate);
                if (distSq < fallbackDistSq)
                {
                    fallbackDistSq = distSq;
                    fallback = i;
                }

                if (distSq < bestDistSq && !BridgeCrossesOuter(outer, i, from, candidate))
                {
                    bestDistSq = distSq;
                    best = i;
                }
            }

            return best >= 0 ? best : fallback;
        }

        static bool BridgeCrossesOuter(List<DrawPoint> outer, int candidateIndex, DrawPoint from, DrawPoint to)
        {
            int n = outer.Count;
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                if (i == candidateIndex || next == candidateIndex)
                {
                    continue; // the bridge is expected to touch its own endpoint; that does not count as crossing
                }
                if (SegmentsProperlyIntersect(from, to, outer[i], outer[next]))
                {
                    return true;
                }
            }
            return false;
        }

        static bool SegmentsProperlyIntersect(DrawPoint a1, DrawPoint a2, DrawPoint b1, DrawPoint b2)
        {
            float d1 = Cross(b1, b2, a1);
            float d2 = Cross(b1, b2, a2);
            float d3 = Cross(a1, a2, b1);
            float d4 = Cross(a1, a2, b2);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }

        static float DistanceSq(DrawPoint a, DrawPoint b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }

        static List<DrawPoint> CleanContour(List<DrawPoint> source)
        {
            var result = new List<DrawPoint>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                if (result.Count == 0 || result[result.Count - 1] != source[i])
                {
                    result.Add(source[i]);
                }
            }

            if (result.Count > 1 && result[0] == result[result.Count - 1])
            {
                result.RemoveAt(result.Count - 1);
            }
            return result;
        }

        static bool PointInPolygon(DrawPoint p, List<DrawPoint> polygon)
        {
            bool inside = false;
            int n = polygon.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                DrawPoint a = polygon[j];
                DrawPoint b = polygon[i];
                if ((a.Y > p.Y) != (b.Y > p.Y))
                {
                    float t = (p.Y - a.Y) / (b.Y - a.Y);
                    float x = a.X + t * (b.X - a.X);
                    if (x > p.X)
                    {
                        inside = !inside;
                    }
                }
            }
            return inside;
        }

        // -- Stroke: connect adjacent points per subpath; on Close() Flatten already appended the first point at the end, so the closing segment comes for free --

        internal static void Stroke(MeshDrawer target, List<List<DrawPoint>> subpaths, float thickness)
        {
            foreach (List<DrawPoint> subpath in subpaths)
            {
                for (int i = 0; i < subpath.Count - 1; i++)
                {
                    DrawPoint a = subpath[i];
                    DrawPoint b = subpath[i + 1];
                    target.Line(a.X, a.Y, b.X, b.Y, thickness);
                }
            }
        }

        // -- Simple polygon triangulation (ear clipping, convex/concave; holes already bridged into simple polygons by Fill; self-intersection not supported) --

        static void FillPolygon(MeshDrawer target, IReadOnlyList<DrawPoint> points)
        {
            List<int> triangles = Triangulate(points);
            for (int i = 0; i < triangles.Count; i += 3)
            {
                target.Tri(triangles[i], triangles[i + 1], triangles[i + 2]);
            }
            for (int i = 0; i < points.Count; i++)
            {
                target.PosD(points[i].X, points[i].Y);
            }
        }

        static List<int> Triangulate(IReadOnlyList<DrawPoint> polygon)
        {
            int n = polygon.Count;
            var order = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                order.Add(i);
            }

            if (SignedArea(polygon) < 0f)
            {
                order.Reverse();
            }

            var triangles = new List<int>((n - 2) * 3);
            int guard = 0;
            while (order.Count > 3 && guard++ < n * n + 16)
            {
                bool clipped = false;
                for (int i = 0; i < order.Count; i++)
                {
                    int iPrev = order[(i - 1 + order.Count) % order.Count];
                    int iCur = order[i];
                    int iNext = order[(i + 1) % order.Count];
                    if (!IsEar(polygon, order, iPrev, iCur, iNext))
                    {
                        continue;
                    }

                    triangles.Add(iPrev);
                    triangles.Add(iCur);
                    triangles.Add(iNext);
                    order.RemoveAt(i);
                    clipped = true;
                    break;
                }

                if (!clipped)
                {
                    // Degenerate/self-intersecting contour: stop ear clipping and keep the part already triangulated, rather than throwing and breaking the whole node rebuild.
                    break;
                }
            }

            if (order.Count == 3)
            {
                triangles.Add(order[0]);
                triangles.Add(order[1]);
                triangles.Add(order[2]);
            }

            return triangles;
        }

        static bool IsEar(IReadOnlyList<DrawPoint> polygon, List<int> order, int iPrev, int iCur, int iNext)
        {
            DrawPoint a = polygon[iPrev];
            DrawPoint b = polygon[iCur];
            DrawPoint c = polygon[iNext];
            if (Cross(a, b, c) <= 0f)
            {
                return false;
            }

            for (int i = 0; i < order.Count; i++)
            {
                int idx = order[i];
                if (idx == iPrev || idx == iCur || idx == iNext)
                {
                    continue;
                }

                if (PointInTriangle(polygon[idx], a, b, c))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Positive means counterclockwise (CCW).</summary>
        static float SignedArea(IReadOnlyList<DrawPoint> polygon)
        {
            float area = 0f;
            int n = polygon.Count;
            for (int i = 0; i < n; i++)
            {
                DrawPoint a = polygon[i];
                DrawPoint b = polygon[(i + 1) % n];
                area += a.X * b.Y - b.X * a.Y;
            }
            return area * 0.5f;
        }

        static float Cross(DrawPoint a, DrawPoint b, DrawPoint c)
            => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

        static bool PointInTriangle(DrawPoint p, DrawPoint a, DrawPoint b, DrawPoint c)
        {
            float d1 = Cross(a, b, p);
            float d2 = Cross(b, c, p);
            float d3 = Cross(c, a, p);
            const float epsilon = 0.000001f;
            return d1 > epsilon && d2 > epsilon && d3 > epsilon;
        }
    }
}
