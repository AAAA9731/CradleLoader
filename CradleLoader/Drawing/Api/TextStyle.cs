using System;

namespace CradleLoader.Drawing
{
    /// <summary>水平对齐，语义与文本锚点在 <see cref="DrawContext.DrawText"/> 传入位置上的对齐方式一致。</summary>
    public enum TextHorizontalAlign
    {
        /// <summary>文本左端对齐绘制位置。</summary>
        Left,
        /// <summary>文本水平居中于绘制位置。</summary>
        Center,
        /// <summary>文本右端对齐绘制位置。</summary>
        Right,
    }

    /// <summary>垂直对齐。</summary>
    public enum TextVerticalAlign
    {
        /// <summary>文本块上边对齐绘制位置。</summary>
        Top,
        /// <summary>文本块垂直居中于绘制位置。</summary>
        Middle,
        /// <summary>文本块下边对齐绘制位置。</summary>
        Bottom,
    }

    /// <summary>
    /// 文本样式。Drawing 只接受已求值的字面量文本（见 <see cref="DrawContext.DrawText"/>），不接收本地化键；
    /// 语言切换后由调用方重新取文案并调用 <c>DrawNode.Invalidate()</c>。
    /// </summary>
    public sealed class TextStyle : IEquatable<TextStyle>
    {
        /// <summary>字号，传给原版 <c>TextRenderer.Size</c>，缺省 22。</summary>
        public float FontSize { get; set; } = 22f;

        /// <summary>0xAARRGGBB。</summary>
        public uint ColorArgb { get; set; } = 0xFFFFFFFFu;

        /// <summary>字符描边颜色；<c>null</c> 表示不描边。</summary>
        public uint? BorderColorArgb { get; set; }

        /// <summary>文本相对绘制位置的水平对齐，缺省 <see cref="TextHorizontalAlign.Left"/>。</summary>
        public TextHorizontalAlign HorizontalAlign { get; set; } = TextHorizontalAlign.Left;

        /// <summary>文本块相对绘制位置的垂直对齐，缺省 <see cref="TextVerticalAlign.Top"/>。</summary>
        public TextVerticalAlign VerticalAlign { get; set; } = TextVerticalAlign.Top;

        /// <summary>是否粗体，缺省 <c>false</c>。</summary>
        public bool Bold { get; set; }

        /// <summary>是否斜体，缺省 <c>false</c>。</summary>
        public bool Italic { get; set; }

        /// <summary>行距，按字号的倍数，和原版 <c>TextRenderer.LineSpacing</c> 同一含义；缺省 1.5 与原版一致。</summary>
        public float LineSpacing { get; set; } = 1.5f;

        /// <summary>字距，按字形宽度的倍数，和原版 <c>TextRenderer.LetterSpacing</c> 同一含义；缺省 1.05 与原版一致，1 是字挨字。</summary>
        public float LetterSpacing { get; set; } = 1.05f;

        /// <summary>复制一份全部字段相同的新样式。</summary>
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

    /// <summary>一次 <c>DrawingAPI.MeasureText</c> 的结果，单位是像素，与绘制命令同一套单位。</summary>
    public readonly struct TextMeasurement : IEquatable<TextMeasurement>
    {
        /// <summary>用宽高构造一个结果，单位像素；一般由 <c>DrawingAPI.MeasureText</c> 返回，不用自己构造。</summary>
        public TextMeasurement(float width, float height)
        {
            Width = width;
            Height = height;
        }

        /// <summary>排版后的宽，单位像素（原版 <c>TextRenderer.get_swidth_px</c>）。</summary>
        public float Width { get; }

        /// <summary>排版后的高，单位像素（原版 <c>TextRenderer.get_sheight_px</c>）。</summary>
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
