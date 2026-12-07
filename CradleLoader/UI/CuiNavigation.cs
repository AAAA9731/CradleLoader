using System;
using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>方向键的方向，取值和原版的 AIM 一样（左 0、上 1、右 2、下 3）。</summary>
    public enum CuiDirection
    {
        /// <summary>左，原版 AIM 值 0。</summary>
        Left = 0,
        /// <summary>上，原版 AIM 值 1。</summary>
        Up = 1,
        /// <summary>右，原版 AIM 值 2。</summary>
        Right = 2,
        /// <summary>下，原版 AIM 值 3。</summary>
        Down = 3,
    }

    /// <summary>
    /// 导航连接的一端：一个按钮（滑条、输入框也是按钮），一组按钮（单选、多选、按钮组的容器），
    /// 或一块面板（画布、流式面板，取直接放在它里面的按钮）。可以直接传 <see cref="aBtn"/>、<see cref="BtnContainer{T}"/>、<see cref="Designer"/>，会自动转换。
    /// </summary>
    public readonly struct CuiNavTarget
    {
        readonly aBtn button;
        readonly BtnContainer<aBtn> container;
        readonly Designer panel;

        CuiNavTarget(aBtn button, BtnContainer<aBtn> container, Designer panel)
        {
            this.button = button;
            this.container = container;
            this.panel = panel;
        }

        /// <summary>把单个按钮当作一端（滑条、输入框也是按钮）。</summary>
        public static implicit operator CuiNavTarget(aBtn button) => new CuiNavTarget(button, null, null);

        /// <summary>把一组按钮（单选、多选、按钮组的容器）当作一端，取组里的全部按钮。</summary>
        public static implicit operator CuiNavTarget(BtnContainer<aBtn> container) => new CuiNavTarget(null, container, null);

        /// <summary>把一块面板（画布、流式面板）当作一端，取直接放在它里面的按钮。</summary>
        public static implicit operator CuiNavTarget(Designer panel) => new CuiNavTarget(null, null, panel);

        /// <summary>这一端的按钮和它们最终的位置；一组按钮时是组里的全部。</summary>
        internal List<CuiNavigation.Node> Nodes()
        {
            var nodes = new List<CuiNavigation.Node>();
            if (button != null)
            {
                nodes.Add(new CuiNavigation.Node(button, CuiNavigation.PositionInWindow(button.transform)));
            }
            else if (container != null)
            {
                for (int i = 0; i < container.Length; i++)
                {
                    aBtn item = container.Get(i);
                    if (item != null)
                    {
                        nodes.Add(new CuiNavigation.Node(item, CuiNavigation.SlotPosition(container, item)));
                    }
                }
            }
            else if (panel != null && panel.BCon != null)
            {
                // 面板里直接放的按钮（列表行也在这里）；面板里的单选组等自己的按钮不算，交给原版连。
                for (int i = 0; i < panel.BCon.Length; i++)
                {
                    aBtn item = panel.BCon.Get(i);
                    if (item != null)
                    {
                        nodes.Add(new CuiNavigation.Node(item, CuiNavigation.PositionInWindow(item.transform)));
                    }
                }
            }

            return nodes;
        }
    }

    /// <summary>
    /// 手动指定方向键导航，用于画布这类按坐标放的界面（原版按行自动连，画布里没有"行"）。
    /// <see cref="Link"/> 双向，<see cref="Set"/> 单向，都标成"优先"：原版按行重算导航时不覆盖。
    /// 例外：设了循环（NaviLoop）的按钮组，载体动画放完时原版 refineBtnConnection 会重新连组边缘的按钮。
    /// 目标按钮被藏起来（<see cref="CuiBinder.Visible(IDesignerBlock, object, string, Func{bool})"/>，原版的 hide()）时，原版沿同一方向继续找下一个能选的按钮。
    /// </summary>
    /// <remarks>一组按钮（单选、多选、按钮组）当一个整体：组内的导航交给原版，连接接在组靠这个方向那一边的按钮上。连接要在控件都放好之后做（画布 End 之后）。</remarks>
    public static class CuiNavigation
    {
        /// <summary>按位置判断"同一边"时的容差：2 像素（Unity 单位，1 单位 = 64 像素）。</summary>
        const float EdgeTolerance = 2f / 64f;

        /// <summary>
        /// 双向连接：在 <paramref name="from"/> 上按 <paramref name="direction"/> 到 <paramref name="to"/>，在 <paramref name="to"/> 上按反方向回到 <paramref name="from"/>。
        /// 同一个方向连过别的会被这次顶掉。一端是一组按钮时，用组里靠这一边的按钮，各自连到另一端离它最近的按钮。
        /// </summary>
        public static void Link(CuiNavTarget from, CuiDirection direction, CuiNavTarget to)
        {
            CuiDirection back = Opposite(direction);
            List<Node> fromEdge = Edge(from.Nodes(), direction);
            List<Node> toEdge = Edge(to.Nodes(), back);
            if (fromEdge.Count == 0 || toEdge.Count == 0)
            {
                return;
            }

            foreach (Node node in fromEdge)
            {
                node.Button.setNaviAim((int)direction, Nearest(node, toEdge, direction), reversible: false, important: true);
            }

            foreach (Node node in toEdge)
            {
                node.Button.setNaviAim((int)back, Nearest(node, fromEdge, direction), reversible: false, important: true);
            }
        }

        /// <summary>
        /// 单向连接：只设 <paramref name="from"/> 按 <paramref name="direction"/> 到 <paramref name="to"/>，不动 <paramref name="to"/> 回来的方向。
        /// 生成代码用它写自动导航（各按各的最近，不一定互相对应）；手动指定一般用 <see cref="Link"/>。
        /// </summary>
        public static void Set(CuiNavTarget from, CuiDirection direction, CuiNavTarget to)
        {
            List<Node> fromEdge = Edge(from.Nodes(), direction);
            List<Node> toEdge = Edge(to.Nodes(), Opposite(direction));
            if (toEdge.Count == 0)
            {
                return;
            }

            foreach (Node node in fromEdge)
            {
                node.Button.setNaviAim((int)direction, Nearest(node, toEdge, direction), reversible: false, important: true);
            }
        }

        /// <summary>在 <paramref name="target"/> 上按 <paramref name="direction"/> 不移动（原版的做法：连到自己）。一组按钮时作用在靠这一边的按钮上。</summary>
        public static void Block(CuiNavTarget target, CuiDirection direction)
        {
            foreach (Node node in Edge(target.Nodes(), direction))
            {
                node.Button.setNaviAim((int)direction, node.Button, reversible: false, important: true);
            }
        }

        internal readonly struct Node
        {
            internal Node(aBtn button, Vector3 position)
            {
                Button = button;
                Position = position;
            }

            internal aBtn Button { get; }

            /// <summary>在所在窗口里的位置（Unity 单位，y 向上）。</summary>
            internal Vector3 Position { get; }
        }

        /// <summary>
        /// <paramref name="transform"/> 在它所在窗口里的位置（y 向上）：一路把 localPosition 加到最外层的窗口为止，不含窗口自己的变换。
        /// 构建时窗口可能还在出现动画里（缩放不是 1），用世界坐标比远近会失真。
        /// </summary>
        internal static Vector3 PositionInWindow(Transform transform)
        {
            Transform window = OutermostDesigner(transform);
            Vector3 sum = Vector3.zero;
            for (Transform t = transform; t != null && t != window; t = t.parent)
            {
                sum += t.localPosition;
            }

            return sum;
        }

        /// <summary>
        /// 组里一个按钮放好之后的位置。组里的按钮由原版的排布器（ObjCarrierCon）一个个滑进格子，刚建好时还没到位，
        /// 所以按排布器的格子算（同 ObjCarrierCon.calcBase），再加上组本身在窗口里的位置。排布器拿不到时用按钮现在的位置。
        /// </summary>
        internal static Vector3 SlotPosition(BtnContainer<aBtn> container, aBtn button)
        {
            Transform transform = button.transform;
            if (!(container.Carr is ObjCarrierCon carrier) || button.carr_index < 0 || transform.parent == null)
            {
                return PositionInWindow(transform);
            }

            // 格子坐标在组自己的坐标系里，组可能按 DsnDataRadio.scale 等缩放过。
            Vector2 slot = SlotLocal(carrier, button.carr_index, SlotCount(container, carrier));
            Vector3 scale = transform.parent.localScale;
            return PositionInWindow(transform.parent) + new Vector3(slot.x * scale.x, slot.y * scale.y, 0f);
        }

        /// <summary>排布器的格子数，同原版 ObjCarrierCon.CalcAllBtn 算的 carr_len：算过就用它，没算过时照它的规则算。</summary>
        static int SlotCount(BtnContainer<aBtn> container, ObjCarrierCon carrier)
        {
            if (carrier.carr_len >= 0)
            {
                return carrier.carr_len;
            }

            int length = container.carr_fix_length >= 0 ? container.carr_fix_length : container.Length;
            int count = length;
            for (int i = Math.Min(length, container.Length) - 1; i >= 0; i--)
            {
                aBtn item = container.Get(i);
                if (item != null && item.carr_index >= 0)
                {
                    count = Math.Max(count, item.carr_index + 1);
                }
            }

            return count;
        }

        static Vector2 SlotLocal(ObjCarrierCon carrier, int index, int count)
        {
            if (count <= 1)
            {
                return new Vector2(carrier.conbase_x, carrier.conbase_y);
            }

            int columns = carrier.set_clmn == 0 ? count : carrier.set_clmn;
            int row = carrier.set_clmn != 0 ? index / carrier.set_clmn : 0;
            int column = carrier.set_clmn == 0 ? index : index % carrier.set_clmn;
            float x = carrier.conbase_x;
            float y = carrier.conbase_y;
            if (carrier.bounds_w != 0f || carrier.bounds_h != 0f)
            {
                float span = columns - 1;
                int rows = Mathf.CeilToInt((float)count / columns);
                if (carrier.intv_x != 0f)
                {
                    x += -0.5f * carrier.bounds_w + carrier.intv_x * column;
                }
                else if (span > 0f)
                {
                    x += (-0.5f + column / span) * carrier.bounds_w;
                }

                if (carrier.intv_y != 0f)
                {
                    y += -0.5f * carrier.bounds_h + carrier.intv_y * row;
                }
                else if (rows > 1)
                {
                    y += (-0.5f + row / (float)(rows - 1)) * carrier.bounds_h;
                }
            }
            else
            {
                x += carrier.intv_x * column;
                y += carrier.intv_y * row;
            }

            return new Vector2(x, y);
        }

        static Transform OutermostDesigner(Transform transform)
        {
            Designer designer = transform.parent != null ? transform.parent.GetComponentInParent<Designer>(true) : null;
            while (designer != null && designer.transform.parent != null)
            {
                Designer outer = designer.transform.parent.GetComponentInParent<Designer>(true);
                if (outer == null)
                {
                    break;
                }

                designer = outer;
            }

            return designer != null ? designer.transform : null;
        }

        static CuiDirection Opposite(CuiDirection direction) => direction switch
        {
            CuiDirection.Left => CuiDirection.Right,
            CuiDirection.Right => CuiDirection.Left,
            CuiDirection.Up => CuiDirection.Down,
            _ => CuiDirection.Up,
        };

        /// <summary>组里靠 <paramref name="direction"/> 那一边的按钮；只有一个按钮时就是它。</summary>
        static List<Node> Edge(List<Node> nodes, CuiDirection direction)
        {
            if (nodes.Count <= 1)
            {
                return nodes;
            }

            float best = float.MinValue;
            foreach (Node node in nodes)
            {
                best = Math.Max(best, Along(node.Position, direction));
            }

            var edge = new List<Node>();
            foreach (Node node in nodes)
            {
                if (Along(node.Position, direction) >= best - EdgeTolerance)
                {
                    edge.Add(node);
                }
            }

            return edge;
        }

        /// <summary>位置在 <paramref name="direction"/> 方向上有多靠前（越大越靠那一边）。</summary>
        static float Along(Vector3 position, CuiDirection direction) => direction switch
        {
            CuiDirection.Left => -position.x,
            CuiDirection.Right => position.x,
            CuiDirection.Up => position.y,
            _ => -position.y,
        };

        /// <summary>候选里离 <paramref name="node"/> 最近的：左右连接先比竖直方向的偏差，上下连接先比水平方向的偏差。</summary>
        static aBtn Nearest(Node node, List<Node> candidates, CuiDirection direction)
        {
            bool horizontal = direction == CuiDirection.Left || direction == CuiDirection.Right;
            aBtn nearest = null;
            float bestCross = float.MaxValue;
            float bestAlong = float.MaxValue;
            foreach (Node candidate in candidates)
            {
                Vector3 delta = candidate.Position - node.Position;
                float cross = Math.Abs(horizontal ? delta.y : delta.x);
                float along = Math.Abs(horizontal ? delta.x : delta.y);
                if (cross < bestCross - EdgeTolerance || (Math.Abs(cross - bestCross) <= EdgeTolerance && along < bestAlong))
                {
                    nearest = candidate.Button;
                    bestCross = cross;
                    bestAlong = along;
                }
            }

            return nearest;
        }
    }
}
