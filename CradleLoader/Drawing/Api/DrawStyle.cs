using System;

namespace CradleLoader.Drawing
{
    /// <summary>Fill color. <see cref="ColorArgb"/> is a 32-bit color in 0xAARRGGBB order, the same as ver029 color codes.</summary>
    public readonly struct DrawPaint : IEquatable<DrawPaint>
    {
        /// <summary>Creates a fill from a 0xAARRGGBB color; e.g. <c>0xFFFF0000</c> is opaque red.</summary>
        public DrawPaint(uint colorArgb)
        {
            ColorArgb = colorArgb;
        }

        /// <summary>Fill color, 0xAARRGGBB.</summary>
        public uint ColorArgb { get; }

        /// <summary>Creates a fill from a 0xAARRGGBB color; same as the constructor.</summary>
        public static DrawPaint FromArgb(uint colorArgb) => new DrawPaint(colorArgb);

        public bool Equals(DrawPaint other) => ColorArgb == other.ColorArgb;

        public override bool Equals(object obj) => obj is DrawPaint other && Equals(other);

        public override int GetHashCode() => (int)ColorArgb;

        public override string ToString() => $"#{ColorArgb:X8}";

        public static bool operator ==(DrawPaint left, DrawPaint right) => left.Equals(right);

        public static bool operator !=(DrawPaint left, DrawPaint right) => !left.Equals(right);
    }

    /// <summary>Stroke style: color + width (pixels).</summary>
    public readonly struct DrawStroke : IEquatable<DrawStroke>
    {
        /// <summary>Creates a stroke from a color and line width.</summary>
        public DrawStroke(uint colorArgb, float thickness)
        {
            if (thickness <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(thickness), thickness, "Stroke thickness must be positive.");
            }

            ColorArgb = colorArgb;
            Thickness = thickness;
        }

        /// <summary>Stroke color, 0xAARRGGBB.</summary>
        public uint ColorArgb { get; }

        /// <summary>Line width in pixels; values less than or equal to 0 are rejected at construction.</summary>
        public float Thickness { get; }

        public bool Equals(DrawStroke other) => ColorArgb == other.ColorArgb && Thickness.Equals(other.Thickness);

        public override bool Equals(object obj) => obj is DrawStroke other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)ColorArgb * 397) ^ Thickness.GetHashCode();
            }
        }

        public override string ToString() => $"#{ColorArgb:X8} x{Thickness}";

        public static bool operator ==(DrawStroke left, DrawStroke right) => left.Equals(right);

        public static bool operator !=(DrawStroke left, DrawStroke right) => !left.Equals(right);
    }

    /// <summary>
    /// A drawable bitmap. Only wraps a <see cref="UnityEngine.Texture2D"/> supplied by the caller and does not touch the game's internal atlas/resource system;
    /// Drawing does not load or cache the texture itself, it only reads its pixel size and contents when drawing.
    /// </summary>
    /// <remarks>
    /// Screen nodes use one <c>MeshDrawer</c> per image (images of the same texture share one material); Map nodes keep one cached mesh per image,
    /// copied each frame to the Effect Mesh through <c>RotaTempMeshDrawer</c>, the same proven path as text.
    /// </remarks>
    public sealed class DrawImage
    {
        /// <summary>Wraps a texture; throws <see cref="ArgumentNullException"/> when <paramref name="texture"/> is <c>null</c>.</summary>
        public DrawImage(UnityEngine.Texture2D texture)
        {
            Texture = texture ?? throw new ArgumentNullException(nameof(texture));
        }

        internal UnityEngine.Texture2D Texture { get; }

        /// <summary>Texture width in pixels, i.e. <c>Texture2D.width</c>.</summary>
        public int PixelWidth => Texture.width;

        /// <summary>Texture height in pixels, i.e. <c>Texture2D.height</c>.</summary>
        public int PixelHeight => Texture.height;
    }

    /// <summary>Optional style for drawing an image: tint and source rectangle crop (pixel coordinates; <c>null</c> means the whole texture).</summary>
    public sealed class DrawImageStyle
    {
        /// <summary>Tint, 0xAARRGGBB, multiplied into the texture color as the vertex color.</summary>
        public uint TintArgb { get; set; } = 0xFFFFFFFFu;

        /// <summary>
        /// Uses only this part of the texture, in texture pixels; the whole texture when null. A <see cref="DrawRect"/> like the draw target, with X/Y as the center
        /// (use <see cref="DrawRect.FromCorner"/> to build from a corner); Y counts up from the texture's bottom edge.
        /// </summary>
        public DrawRect? SourcePixelRect { get; set; }
    }
}
