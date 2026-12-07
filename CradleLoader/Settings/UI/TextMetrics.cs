using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// Measured size of a text block; needs the Publicizer to access <c>FillBlock</c>'s private field <c>Tm</c>.
    /// </summary>
    internal static class TextMetrics
    {
        /// <summary>
        /// Actual height taken by the text (pixels, including top and bottom padding); 0 for empty text. Uses <c>Tm.get_sheight_px()</c> rather than the public
        /// <c>FillBlock.get_sheight_px()</c> because the latter always returns the fixed value for fixed-height blocks.
        /// </summary>
        internal static float TextHeightOf(FillBlock block)
        {
            TextRenderer renderer = block?.Tm;
            return renderer == null ? 0f : renderer.get_sheight_px() + block.margin_y * 2f;
        }
    }
}
