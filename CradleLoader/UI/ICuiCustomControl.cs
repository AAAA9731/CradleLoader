using CradleLoader.Drawing;

namespace CradleLoader.UI
{
    /// <summary>
    /// Drawing contract for a custom control (the Custom element in .cui): implemented by the mod's own backend C# class, which draws the control content (paths, images, text) directly with
    /// the DrawContext of <see cref="CradleLoader.Drawing"/> instead of declarative DsnData* data.
    /// Generated code <c>new</c>s the type named in the .cui directly, so it needs a public parameterless constructor.
    /// </summary>
    public interface ICuiCustomControl
    {
        /// <summary>
        /// Called once on the first build, and again on every <see cref="CuiCustomControl.Invalidate"/> (which the control calls itself when its state changes and needs redrawing).
        /// <paramref name="ctx"/> is valid only during this call; do not keep it across frames.
        /// </summary>
        void Draw(DrawContext ctx, CuiCustomControlBounds bounds);
    }

    /// <summary>The placeholder size passed to <see cref="ICuiCustomControl.Draw"/>: the pixel width and height declared for this Custom element in the .cui.</summary>
    public readonly struct CuiCustomControlBounds
    {
        /// <summary>Builds from width and height in pixels; normally passed by CradleLoader to <see cref="ICuiCustomControl.Draw"/>, no need to construct it yourself.</summary>
        public CuiCustomControlBounds(float width, float height)
        {
            Width = width;
            Height = height;
        }

        /// <summary>Placeholder width in pixels.</summary>
        public float Width { get; }

        /// <summary>Placeholder height in pixels.</summary>
        public float Height { get; }
    }
}
