using System;

namespace CradleLoader.Drawing
{
    /// <summary>Horizontal alignment; same meaning as how the text anchor aligns to the position passed to <see cref="DrawContext.DrawText"/>.</summary>
    public enum TextHorizontalAlign
    {
        /// <summary>Text's left end aligns to the draw position.</summary>
        Left,
        /// <summary>Text is horizontally centered on the draw position.</summary>
        Center,
        /// <summary>Text's right end aligns to the draw position.</summary>
        Right,
    }

    /// <summary>Vertical alignment.</summary>
    public enum TextVerticalAlign
    {
        /// <summary>Top of the text block aligns to the draw position.</summary>
        Top,
        /// <summary>Text block is vertically centered on the draw position.</summary>
        Middle,
        /// <summary>Bottom of the text block aligns to the draw position.</summary>
        Bottom,
    }

    /// <summary>
    /// Text style. Drawing accepts only already-evaluated literal text (see <see cref="DrawContext.DrawText"/>), not localization keys;
    /// after a language change the caller fetches the strings again and calls <c>DrawNode.Invalidate()</c>.
    /// </summary>
    public sealed class TextStyle : IEquatable<TextStyle>
    {
        /// <summary>Font size, passed to the game's <c>TextRenderer.Size</c>; defaults to 22.</summary>
        public float FontSize { get; set; } = 22f;

        /// <summary>0xAARRGGBB.</summary>
        public uint ColorArgb { get; set; } = 0xFFFFFFFFu;

        /// <summary>Glyph outline color; <c>null</c> means no outline.</summary>
        public uint? BorderColorArgb { get; set; }

        /// <summary>Horizontal alignment of the text relative to the draw position; defaults to <see cref="TextHorizontalAlign.Left"/>.</summary>
        public TextHorizontalAlign HorizontalAlign { get; set; } = TextHorizontalAlign.Left;

        /// <summary>Vertical alignment of the text block relative to the draw position; defaults to <see cref="TextVerticalAlign.Top"/>.</summary>
        public TextVerticalAlign VerticalAlign { get; set; } = TextVerticalAlign.Top;

        /// <summary>Whether bold; defaults to <c>false</c>.</summary>
        public bool Bold { get; set; }

        /// <summary>Whether italic; defaults to <c>false</c>.</summary>
        public bool Italic { get; set; }

        /// <summary>Line spacing as a multiple of font size, same meaning as the game's <c>TextRenderer.LineSpacing</c>; the default 1.5 matches the game.</summary>
        public float LineSpacing { get; set; } = 1.5f;

        /// <summary>Letter spacing as a multiple of glyph width, same meaning as the game's <c>TextRenderer.LetterSpacing</c>; the default 1.05 matches the game, and 1 means glyphs touch.</summary>
        public float LetterSpacing { get; set; } = 1.05f;

        /// <summary>Creates a new style with all fields copied.</summary>
        public TextStyle Clone() => new TextStyle
        {
            FontSize = FontSize,
            ColorArgb = ColorArgb,
            BorderColorArgb = BorderColorArgb,
            HorizontalAlign = HorizontalAlign,
            VerticalAlign = VerticalAlign,
            Bold = Bold,
            Italic = Italic,
            LineSpacing = LineSpacing,
            LetterSpacing = LetterSpacing,
        };

        public bool Equals(TextStyle other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return FontSize.Equals(other.FontSize) && ColorArgb == other.ColorArgb
                && BorderColorArgb == other.BorderColorArgb && HorizontalAlign == other.HorizontalAlign
                && VerticalAlign == other.VerticalAlign && Bold == other.Bold && Italic == other.Italic
                && LineSpacing.Equals(other.LineSpacing) && LetterSpacing.Equals(other.LetterSpacing);
        }

        public override bool Equals(object obj) => Equals(obj as TextStyle);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = FontSize.GetHashCode();
                hash = (hash * 397) ^ (int)ColorArgb;
                hash = (hash * 397) ^ (BorderColorArgb?.GetHashCode() ?? 0);
                hash = (hash * 397) ^ (int)HorizontalAlign;
                hash = (hash * 397) ^ (int)VerticalAlign;
                hash = (hash * 397) ^ Bold.GetHashCode();
                hash = (hash * 397) ^ Italic.GetHashCode();
                hash = (hash * 397) ^ LineSpacing.GetHashCode();
                hash = (hash * 397) ^ LetterSpacing.GetHashCode();
                return hash;
            }
        }
    }

    /// <summary>Result of one <c>DrawingAPI.MeasureText</c>, in pixels, the same unit as draw commands.</summary>
    public readonly struct TextMeasurement : IEquatable<TextMeasurement>
    {
        /// <summary>Creates a result from width and height in pixels; normally returned by <c>DrawingAPI.MeasureText</c>, no need to construct it yourself.</summary>
        public TextMeasurement(float width, float height)
        {
            Width = width;
            Height = height;
        }

        /// <summary>Laid-out width in pixels (the game's <c>TextRenderer.get_swidth_px</c>).</summary>
        public float Width { get; }

        /// <summary>Laid-out height in pixels (the game's <c>TextRenderer.get_sheight_px</c>).</summary>
        public float Height { get; }

        public bool Equals(TextMeasurement other) => Width.Equals(other.Width) && Height.Equals(other.Height);

        public override bool Equals(object obj) => obj is TextMeasurement other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (Width.GetHashCode() * 397) ^ Height.GetHashCode();
            }
        }

        public override string ToString() => $"{Width}x{Height}";

        public static bool operator ==(TextMeasurement left, TextMeasurement right) => left.Equals(right);

        public static bool operator !=(TextMeasurement left, TextMeasurement right) => !left.Equals(right);
    }
}
