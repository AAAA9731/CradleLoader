namespace CradleLoader.Drawing.Internal
{
    internal enum DrawOpKind
    {
        Path,
        Image,
        Text,
    }

    /// <summary>
    /// One draw command recorded by <see cref="DrawContext"/>, replayed by <see cref="RenderNode.Rebuild"/> when a node is rebuilt.
    /// Fields are used according to <see cref="Kind"/>; not split into subtypes, to reduce allocations.
    /// </summary>
    internal sealed class DrawOp
    {
        internal DrawOpKind Kind;

        // Path: the command copied at record time; at least one of Fill/Stroke is set.
        internal DrawPathCommand[] PathCommands;
        internal DrawPaint? Fill;
        internal DrawStroke? Stroke;

        // Image: a null SourceRect means the whole texture.
        internal DrawImage Image;
        internal DrawRect Destination;
        internal DrawRect? SourceRect;
        internal uint TintArgb;

        // Text: the style is a copy taken at record time.
        internal string Text;
        internal TextStyle TextStyle;
        internal DrawPoint Position;
    }
}
