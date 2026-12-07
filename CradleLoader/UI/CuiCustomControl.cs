using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CradleLoader.Drawing;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// 把一个 <see cref="ICuiCustomControl"/> 挂到占位控件上：占位控件是一个不赋图的 <see cref="DsnDataImg"/>，
    /// 只用来在 .cui 的自动排布里占一块 Width×Height 的地方，真正的内容由一个屏幕空间
    /// <see cref="DrawingSurface"/> 绘制，用 <see cref="DrawingSurface.Follow(Transform, DrawPoint)"/> 跟随占位控件的位置与深度（画在它前面）。
    /// 首次构建、以及每次 <see cref="Invalidate"/> 时都会回调控件的 Draw。
    /// </summary>
    public static class CuiCustomControl
    {
        // 每个控件挂上去的绘制节点（窗口重建时同一个控件可能挂过几次，释放了的在 Invalidate 时清掉）。
        static readonly ConditionalWeakTable<ICuiCustomControl, List<DrawNode>> nodes = new ConditionalWeakTable<ICuiCustomControl, List<DrawNode>>();

        /// <summary>让 <paramref name="control"/> 重画：控件的状态变了、要换显示内容时调用，下一帧再调一次它的 Draw。</summary>
        public static void Invalidate(ICuiCustomControl control)
        {
            if (control == null || !nodes.TryGetValue(control, out List<DrawNode> list))
            {
                return;
            }

            list.RemoveAll(node => node.IsDisposed);
            foreach (DrawNode node in list)
            {
                node.Invalidate();
            }
        }

        /// <summary>把 <paramref name="control"/> 挂到占位控件上，建一个跟随它的屏幕 Surface 并立即画第一次，返回绘制节点。生成代码调用，一般不用手动调。</summary>
        /// <param name="anchor">占位用的 <see cref="DsnDataImg"/>；不要再手动给它 Assign 图片。</param>
        /// <param name="anchorBlock"><c>designer.addImg(anchor)</c> 的返回值，用来取占位控件的运行期 Transform。</param>
        /// <param name="control">实际绘制内容的后端实现。</param>
        /// <param name="width">.cui 里为这个 Custom 元素声明的宽（像素）。</param>
        /// <param name="height">.cui 里为这个 Custom 元素声明的高（像素）。</param>
        public static DrawNode Attach(DsnDataImg anchor, FillImageBlock anchorBlock, ICuiCustomControl control, float width, float height)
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

            var bounds = new CuiCustomControlBounds(width, height);
            DrawNode node = surface.Add(ctx => control.Draw(ctx, bounds));
            nodes.GetOrCreateValue(control).Add(node);

            // 跟着占位控件走：位置、深度对齐它，窗口隐藏时跟着隐藏，占位控件销毁（关窗）时 Surface 随之释放。
            // 自己画的内容不受原版滚动区的遮罩裁剪：放在可滚动的窗口、面板里时，没有整块落在可视范围内就整块藏起来，免得画到边框和窗口外面。
            Transform anchorTransform = anchorBlock.getTransform();
            Designer panel = anchorTransform != null && anchorTransform.parent != null ? anchorTransform.parent.GetComponentInParent<Designer>(true) : null;
            if (panel != null)
            {
                surface.FollowVisible = () => FullyInView(panel.AttachScroll, anchorTransform, width, height);
            }

            surface.Follow(anchorTransform);

            return node;
        }

        /// <summary>
        /// 占位块（中心在 <paramref name="block"/> 的原点、宽高为像素）整块在滚动区的可视范围里；不在滚动区里时为 true。
        /// 可视范围的算法照原版 <c>ScrollBox.isShowing</c>（视口局部坐标，1 单位 = 64 像素），只是不加它放宽的 30 单位余量、改查四个角。
        /// </summary>
        static bool FullyInView(ScrollBox scroll, Transform block, float width, float height)
        {
            if (scroll == null || scroll.GobView == null || block == null)
            {
                return true;
            }

            float left = scroll.moveable_x * scroll.scroll_x;
            float top = -scroll.moveable_y * scroll.scroll_y;
            float right = left + scroll.view_w;
            float bottom = top - scroll.view_h;
            const float Slack = 1f / 64f;
            float halfW = width * 0.5f / 64f;
            float halfH = height * 0.5f / 64f;
            Transform view = scroll.GobView.transform;
            for (int corner = 0; corner < 4; corner++)
            {
                var local = new Vector3((corner & 1) == 0 ? -halfW : halfW, (corner & 2) == 0 ? -halfH : halfH, 0f);
                Vector3 p = view.InverseTransformPoint(block.TransformPoint(local));
                if (scroll.moveable_x > 0f && (p.x < left - Slack || p.x > right + Slack))
                {
                    return false;
                }

                if (scroll.moveable_y > 0f && (p.y > top + Slack || p.y < bottom - Slack))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
