using System.Collections.Generic;

namespace CradleLoader.Drawing
{
    enum DrawPathVerb
    {
        Move,
        Line,
        Quadratic,
        Cubic,
        Close,
    }

    readonly struct DrawPathCommand
    {
        internal DrawPathCommand(DrawPathVerb verb, DrawPoint p0, DrawPoint p1, DrawPoint p2)
        {
            Verb = verb;
            P0 = p0;
            P1 = p1;
            P2 = p2;
        }

        internal DrawPathVerb Verb { get; }

        internal DrawPoint P0 { get; }

        internal DrawPoint P1 { get; }

        internal DrawPoint P2 { get; }
    }

    /// <summary>
    /// Arbitrary path: lines, quadratic/cubic Bezier curves and subpath closing; can have several subpaths (multiple <see cref="MoveTo"/>) for contours with holes.
    /// The path is only data; flattening, triangulation and caching happen once at render time (see <see cref="Internal.PathGeometry"/>).
    /// </summary>
    /// <remarks>Curves are flattened by adaptive subdivision; fills handle nesting by contour containment depth.</remarks>
    public sealed class DrawPath
    {
        readonly List<DrawPathCommand> commands = new();

        /// <summary>Starts a new subpath at <paramref name="point"/>; returns itself for chaining.</summary>
        public DrawPath MoveTo(DrawPoint point)
        {
            commands.Add(new DrawPathCommand(DrawPathVerb.Move, point, default, default));
            return this;
        }

        /// <summary>Draws a straight line from the current point to <paramref name="point"/>; returns itself for chaining.</summary>
        public DrawPath LineTo(DrawPoint point)
        {
            commands.Add(new DrawPathCommand(DrawPathVerb.Line, point, default, default));
            return this;
        }

        /// <summary>Draws a quadratic Bezier curve from the current point to <paramref name="end"/>; returns itself for chaining.</summary>
        public DrawPath QuadraticTo(DrawPoint control, DrawPoint end)
        {
            commands.Add(new DrawPathCommand(DrawPathVerb.Quadratic, control, end, default));
            return this;
        }

        /// <summary>Draws a cubic Bezier curve from the current point to <paramref name="end"/>; returns itself for chaining.</summary>
        public DrawPath CubicTo(DrawPoint control0, DrawPoint control1, DrawPoint end)
        {
            commands.Add(new DrawPathCommand(DrawPathVerb.Cubic, control0, control1, end));
            return this;
        }

        /// <summary>Closes the current subpath (back to the point of the latest <see cref="MoveTo"/>).</summary>
        public DrawPath Close()
        {
            commands.Add(new DrawPathCommand(DrawPathVerb.Close, default, default, default));
            return this;
        }

        internal IReadOnlyList<DrawPathCommand> Commands => commands;
    }

    /// <summary>How a path is rendered: fill only, stroke only, or both.</summary>
    public sealed class DrawPathStyle
    {
        /// <summary>Fill color; <c>null</c> means no fill.</summary>
        public DrawPaint? Fill { get; set; }

        /// <summary>Stroke style; <c>null</c> means no stroke.</summary>
        public DrawStroke? Stroke { get; set; }

    }
}
