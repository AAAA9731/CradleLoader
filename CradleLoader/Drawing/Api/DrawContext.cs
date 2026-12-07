using System;
using System.Collections.Generic;
using CradleLoader.Drawing.Internal;

namespace CradleLoader.Drawing
{
    /// <summary>
    /// 一次节点构建/重建时用来记录绘制命令的上下文，由 <c>DrawingSurface.Add(...)</c> 的回调接收。
    /// 只有三种绘制：路径（<see cref="DrawPath"/>，矩形、圆、折线等都用路径表达）、图片（<see cref="DrawImage"/>）、
    /// 文本（<see cref="DrawText"/>）。同一节点里所有路径在最下层，其上是图片，最上是文本，图片之间、文本之间按调用顺序；
    /// 需要别的层次时拆成多个节点，用 <see cref="DrawNode.Order"/> 排。
    /// 只在回调执行期间有效：回调返回后继续持有或调用会抛 <see cref="InvalidOperationException"/>。
    /// </summary>
    public sealed class DrawContext
    {
        readonly List<DrawOp> ops = new();
        bool sealedForUse;

        internal DrawContext()
        {
        }

        internal IReadOnlyList<DrawOp> Ops => ops;

        /// <summary>
        /// 填充/描边一条任意路径（直线+贝塞尔曲线，支持多子路径带孔）。曲线自适应细分；
        /// 填充按嵌套包含关系区分外轮廓/洞，见 <see cref="Internal.PathGeometry"/>。两者都要时先填充、再描边。
        /// 命令在调用时拷贝一份，之后再改 <paramref name="path"/> 不影响已录下的内容。
        /// </summary>
        public void DrawPath(DrawPath path, DrawPathStyle style)
        {
            EnsureUsable();
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            if (style == null)
            {
                throw new ArgumentNullException(nameof(style));
            }

            if (!style.Fill.HasValue && !style.Stroke.HasValue)
            {
                return;
            }

            IReadOnlyList<DrawPathCommand> commands = path.Commands;
            var snapshot = new DrawPathCommand[commands.Count];
            for (int i = 0; i < snapshot.Length; i++)
            {
                snapshot[i] = commands[i];
            }

            ops.Add(new DrawOp
            {
                Kind = DrawOpKind.Path,
                PathCommands = snapshot,
                Fill = style.Fill,
                Stroke = style.Stroke,
            });
        }

        /// <summary>把一张贴图绘制到 <paramref name="destination"/>；<paramref name="style"/> 为空时用整张贴图、不上色。</summary>
        public void DrawImage(DrawImage image, DrawRect destination, DrawImageStyle style = null)
        {
            EnsureUsable();
            if (image == null)
            {
                throw new ArgumentNullException(nameof(image));
            }

            ops.Add(new DrawOp
            {
                Kind = DrawOpKind.Image,
                Image = image,
                Destination = destination,
                SourceRect = style?.SourcePixelRect,
                TintArgb = style?.TintArgb ?? 0xFFFFFFFFu,
            });
        }

        /// <summary>在 <paramref name="position"/> 画一段文本，按 <paramref name="style"/> 的对齐方式以这个点为锚。<paramref name="text"/> 必须是已求值的字面量文本，不接受本地化 key；为空时什么都不画。样式在调用时复制一份。</summary>
        public void DrawText(string text, DrawPoint position, TextStyle style)
        {
            EnsureUsable();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (style == null)
            {
                throw new ArgumentNullException(nameof(style));
            }

            ops.Add(new DrawOp
            {
                Kind = DrawOpKind.Text,
                Text = text,
                Position = position,
                TextStyle = style.Clone(),
            });
        }

        /// <summary>构建回调返回后调用：之后再用这个上下文会抛异常，防止调用方保留引用继续画。</summary>
        internal void Seal() => sealedForUse = true;

        void EnsureUsable()
        {
            if (sealedForUse)
            {
                throw new InvalidOperationException(
                    "This DrawContext is only valid during the node build callback; it cannot be used or retained afterward.");
            }
        }
    }
}
