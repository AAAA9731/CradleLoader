using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Applies a <see cref="TextStyle"/> to ver029's <see cref="TextRenderer"/>.
    /// The glyph cache (<see cref="TextMeshCacheEntry"/>) and text measurement (<see cref="TextMeasurementService"/>) share the same
    /// mapping and differ only in alignment: the former uses the style's own alignment, the latter is fixed to top-left so the laid-out pixel size can be read directly.
    /// </summary>
    internal static class TextRendererStyle
    {
        /// <summary>Applies with the style's own alignment.</summary>
        internal static void Apply(TextRenderer renderer, TextStyle style)
            => Apply(renderer, style, ToAlign(style.HorizontalAlign), ToAlignY(style.VerticalAlign));

        /// <summary>Applies with fixed top-left alignment, for measuring text: alignment does not affect size, and a fixed anchor is simpler.</summary>
        internal static void ApplyForMeasurement(TextRenderer renderer, TextStyle style)
            => Apply(renderer, style, ALIGN.LEFT, ALIGNY.TOP);

        static void Apply(TextRenderer renderer, TextStyle style, ALIGN align, ALIGNY alignY)
        {
            renderer
                .Size(style.FontSize)
                .Align(align)
                .AlignY(alignY)
                .Col(style.ColorArgb)
                .Bold(style.Bold)
                .Italic(style.Italic)
                .LineSpacing(style.LineSpacing)
                .LetterSpacing(style.LetterSpacing);

            if (style.BorderColorArgb.HasValue)
            {
                renderer.BorderCol(style.BorderColorArgb.Value);
            }
            else
            {
                // Text slots are reused: with no outline, explicitly clear it to fully transparent (the game checks alpha >= 1 for an outline), or the previous outline color remains.
                renderer.BorderCol(0u);
            }
        }

        static ALIGN ToAlign(TextHorizontalAlign align) => align switch
        {
            TextHorizontalAlign.Left => ALIGN.LEFT,
            TextHorizontalAlign.Right => ALIGN.RIGHT,
            _ => ALIGN.CENTER,
        };

        static ALIGNY ToAlignY(TextVerticalAlign align) => align switch
        {
            TextVerticalAlign.Top => ALIGNY.TOP,
            TextVerticalAlign.Bottom => ALIGNY.BOTTOM,
            _ => ALIGNY.MIDDLE,
        };
    }
}
