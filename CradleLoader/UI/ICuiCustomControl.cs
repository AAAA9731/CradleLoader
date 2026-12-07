using CradleLoader.Drawing;

namespace CradleLoader.UI
{
    /// <summary>
    /// "自定义控件"（.cui 里的 Custom 元素）的绘制契约：由模组自己的后端 C# 类实现，直接用
    /// <see cref="CradleLoader.Drawing"/> 的 DrawContext 画出控件内容（路径、图片、文本），不走 DsnData* 声明式数据。
    /// 生成代码直接 <c>new</c> 出 .cui 里填的类型，所以要有公开的无参构造函数。
    /// </summary>
    public interface ICuiCustomControl
    {
        /// <summary>
        /// 首次构建时调用一次，之后每次 <see cref="CuiCustomControl.Invalidate"/>（状态变了要重画时控件自己调）再调一次。
        /// <paramref name="ctx"/> 只在本次调用期间有效，不要跨帧持有。
        /// </summary>
        void Draw(DrawContext ctx, CuiCustomControlBounds bounds);
    }

    /// <summary>传给 <see cref="ICuiCustomControl.Draw"/> 的占位尺寸：.cui 里为这个 Custom 元素声明的像素宽高。</summary>
    public readonly struct CuiCustomControlBounds
    {
        /// <summary>用宽高构造，单位像素；一般由 CradleLoader 传给 <see cref="ICuiCustomControl.Draw"/>，不用自己构造。</summary>
        public CuiCustomControlBounds(float width, float height)
        {
            Width = width;
            Height = height;
        }

        /// <summary>占位宽，像素。</summary>
        public float Width { get; }

        /// <summary>占位高，像素。</summary>
        public float Height { get; }
    }
}
