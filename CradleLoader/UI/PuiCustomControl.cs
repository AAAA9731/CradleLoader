using System;
using CradleLoader.Drawing;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// 把一个 <see cref="IPuiCustomControl"/> 挂到占位控件上：占位控件是一个不赋图的 <see cref="DsnDataImg"/>，
    /// 只用来在 .cui 的自动排布里占一块 Width×Height 的地方，真正的内容由一个屏幕空间
    /// <see cref="DrawingSurface"/> 绘制，用 <see cref="DrawingSurface.Follow(Transform, DrawPoint)"/> 跟随占位控件的位置与深度（画在它前面）。
    /// 首次构建、以及每次 <see cref="DrawNode.Invalidate"/> 时都会回调 <paramref name="control"/> 的 Draw。
    /// </summary>
    public static class PuiCustomControl
    {
        /// <param name="anchor">占位用的 <see cref="DsnDataImg"/>；不要再手动给它 Assign 图片。</param>
        /// <param name="anchorBlock"><c>designer.addImg(anchor)</c> 的返回值，用来取占位控件的运行期 Transform。</param>
        /// <param name="control">实际绘制内容的后端实现。</param>
        /// <param name="width">.cui 里为这个 Custom 元素声明的宽（像素）。</param>
        /// <param name="height">.cui 里为这个 Custom 元素声明的高（像素）。</param>
        public static DrawNode Attach(DsnDataImg anchor, FillImageBlock anchorBlock, IPuiCustomControl control, float width, float height)
        {
            if (anchor == null)
            {
                throw new ArgumentNullException(nameof(anchor));
            }

            if (anchorBlock == null)
            {
                throw new ArgumentNullException(nameof(anchorBlock));
            }

            if (control == null)
            {
                throw new ArgumentNullException(nameof(control));
            }

            var surface = DrawingAPI.CreateSurface(new DrawingSurfaceOptions
            {
                Space = DrawSpace.Screen,
                Plane = DrawPlane.Hud,
                Lifetime = DrawLifetime.Manual,
                DebugName = anchor.name,
            });

            var bounds = new PuiCustomControlBounds(width, height);
            DrawNode node = surface.Add(ctx => control.Draw(ctx, bounds));

            // 跟着占位控件走：位置、深度对齐它，窗口隐藏时跟着隐藏，占位控件销毁（关窗）时 Surface 随之释放。
            surface.Follow(anchorBlock.getTransform());

            return node;
        }
    }
}
