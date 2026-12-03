namespace CradleLoader.Drawing.Internal
{
    internal enum DrawOpKind
    {
        Path,
        Image,
        Text,
    }

    /// <summary>
    /// <see cref="DrawContext"/> 录下的一条绘制命令，节点重建时由 <see cref="RenderNode.Rebuild"/> 回放。
    /// 字段按 <see cref="Kind"/> 取用，不拆子类型以减少分配。
    /// </summary>
    internal sealed class DrawOp
    {
        internal DrawOpKind Kind;

        // Path：录制时拷下来的命令；Fill/Stroke 至少有一个。
        internal DrawPathCommand[] PathCommands;
        internal DrawPaint? Fill;
        internal DrawStroke? Stroke;

        // Image：SourceRect 为空表示用整张贴图。
        internal DrawImage Image;
        internal DrawRect Destination;
        internal DrawRect? SourceRect;
        internal uint TintArgb;

        // Text：样式是录制时的副本。
        internal string Text;
        internal TextStyle TextStyle;
        internal DrawPoint Position;
    }
}
