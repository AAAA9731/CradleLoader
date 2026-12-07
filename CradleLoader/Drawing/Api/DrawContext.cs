using System;
using System.Collections.Generic;
using CradleLoader.Drawing.Internal;

namespace CradleLoader.Drawing
{
    /// <summary>
    /// Context that records draw commands when a node is built or rebuilt; received by the callback of <c>DrawingSurface.Add(...)</c>.
    /// There are only three kinds of drawing: paths (<see cref="DrawPath"/>; rectangles, circles, polylines etc. are all paths), images (<see cref="DrawImage"/>)
    /// and text (<see cref="DrawText"/>). Within one node all paths are at the bottom, images above them and text on top; images among themselves and text among themselves follow call order.
    /// For other layering, split into several nodes ordered by <see cref="DrawNode.Order"/>.
    /// Valid only while the callback runs: keeping or calling it after the callback returns throws <see cref="InvalidOperationException"/>.
    /// </summary>
    public sealed class DrawContext
    {
        readonly List<DrawOp> ops = new();
        bool sealedForUse;

        internal DrawContext()
        {
        }

        internal IReadOnlyList<DrawOp> Ops => ops;

        /// <summary>
        /// Fills/strokes an arbitrary path (lines + Bezier curves, multiple subpaths with holes supported). Curves are adaptively subdivided;
        /// filling tells outer contours from holes by nesting, see <see cref="Internal.PathGeometry"/>. When both are set, fill is drawn first, then stroke.
        /// The command copies the path when called; later changes to <paramref name="path"/> do not affect what was recorded.
        /// </summary>
        public void DrawPath(DrawPath path, DrawPathStyle style)
        {
            EnsureUsable();
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            if (style == null)
            {
                throw new ArgumentNullException(nameof(style));
            }

            if (!style.Fill.HasValue && !style.Stroke.HasValue)
            {
                return;
            }

            IReadOnlyList<DrawPathCommand> commands = path.Commands;
            var snapshot = new DrawPathCommand[commands.Count];
            for (int i = 0; i < snapshot.Length; i++)
            {
                snapshot[i] = commands[i];
            }

            ops.Add(new DrawOp
            {
                Kind = DrawOpKind.Path,
                PathCommands = snapshot,
                Fill = style.Fill,
                Stroke = style.Stroke,
            });
        }

        /// <summary>Draws a texture into <paramref name="destination"/>; when <paramref name="style"/> is null, uses the whole texture without tint.</summary>
        public void DrawImage(DrawImage image, DrawRect destination, DrawImageStyle style = null)
        {
            EnsureUsable();
            if (image == null)
            {
                throw new ArgumentNullException(nameof(image));
            }

            ops.Add(new DrawOp
            {
                Kind = DrawOpKind.Image,
                Image = image,
                Destination = destination,
                SourceRect = style?.SourcePixelRect,
                TintArgb = style?.TintArgb ?? 0xFFFFFFFFu,
            });
        }

        /// <summary>Draws text at <paramref name="position"/>, anchored at that point by the alignment in <paramref name="style"/>. <paramref name="text"/> must be already-evaluated literal text, not a localization key; nothing is drawn when it is empty. The style is copied when called.</summary>
        public void DrawText(string text, DrawPoint position, TextStyle style)
        {
            EnsureUsable();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (style == null)
            {
                throw new ArgumentNullException(nameof(style));
            }

            ops.Add(new DrawOp
            {
                Kind = DrawOpKind.Text,
                Text = text,
                Position = position,
                TextStyle = style.Clone(),
            });
        }

        /// <summary>Called after the build callback returns: using this context afterwards throws, so callers cannot keep a reference and keep drawing.</summary>
        internal void Seal() => sealedForUse = true;

        void EnsureUsable()
        {
            if (sealedForUse)
            {
                throw new InvalidOperationException(
                    "This DrawContext is only valid during the node build callback; it cannot be used or retained afterward.");
            }
        }
    }
}
