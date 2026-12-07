using System;
using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>Arrow key direction, with the same values as the game's AIM (left 0, up 1, right 2, down 3).</summary>
    public enum CuiDirection
    {
        /// <summary>Left, the game's AIM value 0.</summary>
        Left = 0,
        /// <summary>Up, the game's AIM value 1.</summary>
        Up = 1,
        /// <summary>Right, the game's AIM value 2.</summary>
        Right = 2,
        /// <summary>Down, the game's AIM value 3.</summary>
        Down = 3,
    }

    /// <summary>
    /// One end of a navigation link: a button (sliders and input fields are buttons too), a group of buttons (the container of a radio group, checkbox group or button group),
    /// or a panel (canvas or flow panel; takes the buttons placed directly in it). <see cref="aBtn"/>, <see cref="BtnContainer{T}"/> and <see cref="Designer"/> convert implicitly.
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

        /// <summary>Uses a single button as an end (sliders and input fields are buttons too).</summary>
        public static implicit operator CuiNavTarget(aBtn button) => new CuiNavTarget(button, null, null);

        /// <summary>Uses a group of buttons (the container of a radio group, checkbox group or button group) as an end, taking all its buttons.</summary>
        public static implicit operator CuiNavTarget(BtnContainer<aBtn> container) => new CuiNavTarget(null, container, null);

        /// <summary>Uses a panel (canvas or flow panel) as an end, taking the buttons placed directly in it.</summary>
        public static implicit operator CuiNavTarget(Designer panel) => new CuiNavTarget(null, null, panel);

        /// <summary>The buttons of this end and their final positions; all buttons of the group for a group.</summary>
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
                // Buttons placed directly in the panel (list rows too); buttons owned by radio groups and the like in the panel do not count and are left to the game to link.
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
    /// Manual arrow-key navigation, for UIs placed by coordinates such as canvases (the game links by rows automatically, and a canvas has no "rows").
    /// <see cref="Link"/> is two-way and <see cref="Set"/> one-way; both are marked "preferred" so the game does not overwrite them when it recomputes navigation by rows.
    /// Exception: for button groups with looping (NaviLoop), the game's refineBtnConnection relinks the group's edge buttons when the carrier animation ends.
    /// When the target button is hidden (<see cref="CuiBinder.Visible(IDesignerBlock, object, string, Func{bool})"/>, the game's hide()), the game keeps searching in the same direction for the next selectable button.
    /// </summary>
    /// <remarks>A group of buttons (radio, checkbox or button group) is treated as a whole: navigation inside the group is left to the game, and links attach to the group's buttons on that side. Link after all controls are placed (after canvas End).</remarks>
    public static class CuiNavigation
    {
        /// <summary>Tolerance when judging "same side" by position: 2 pixels (in Unity units, 1 unit = 64 pixels).</summary>
        const float EdgeTolerance = 2f / 64f;

        /// <summary>
        /// Two-way link: <paramref name="direction"/> on <paramref name="from"/> goes to <paramref name="to"/>, and the opposite direction on <paramref name="to"/> goes back to <paramref name="from"/>.
        /// A link already set in the same direction is replaced. When an end is a group, its buttons on that side each link to the nearest button of the other end.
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
        /// One-way link: only sets <paramref name="direction"/> on <paramref name="from"/> to <paramref name="to"/>, leaving the way back from <paramref name="to"/> alone.
        /// Generated code uses it for automatic navigation (each to its own nearest, not necessarily mutual); manual links usually use <see cref="Link"/>.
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

        /// <summary>Pressing <paramref name="direction"/> on <paramref name="target"/> does not move (the game's way: link to itself). For a group, applies to the buttons on that side.</summary>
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

            /// <summary>Position within its window (Unity units, y up).</summary>
            internal Vector3 Position { get; }
        }

        /// <summary>
        /// Position of <paramref name="transform"/> within its window (y up): sums localPosition up to the outermost window, excluding the window's own transform.
        /// During the build the window may still be in its appear animation (scale not 1), so comparing distances in world coordinates would be off.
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
        /// Position of a group button once placed. The game's layout (ObjCarrierCon) slides group buttons into their slots one by one, so they are not in place right after creation;
        /// the slot is computed like the layout does (same as ObjCarrierCon.calcBase), plus the group's own position in the window. When the layout is unavailable, the button's current position is used.
        /// </summary>
        internal static Vector3 SlotPosition(BtnContainer<aBtn> container, aBtn button)
        {
            Transform transform = button.transform;
            if (!(container.Carr is ObjCarrierCon carrier) || button.carr_index < 0 || transform.parent == null)
            {
                return PositionInWindow(transform);
            }

            // Slot coordinates are in the group's own space, and the group may be scaled (DsnDataRadio.scale etc.).
            Vector2 slot = SlotLocal(carrier, button.carr_index, SlotCount(container, carrier));
            Vector3 scale = transform.parent.localScale;
            return PositionInWindow(transform.parent) + new Vector3(slot.x * scale.x, slot.y * scale.y, 0f);
        }

        /// <summary>Number of layout slots, like carr_len computed by the game's ObjCarrierCon.CalcAllBtn: uses it if computed, otherwise computes it by the same rule.</summary>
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

        /// <summary>The group's buttons on the <paramref name="direction"/> side; the only button if there is just one.</summary>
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

        /// <summary>How far the position lies in <paramref name="direction"/> (larger is further toward that side).</summary>
        static float Along(Vector3 position, CuiDirection direction) => direction switch
        {
            CuiDirection.Left => -position.x,
            CuiDirection.Right => position.x,
            CuiDirection.Up => position.y,
            _ => -position.y,
        };

        /// <summary>The candidate nearest to <paramref name="node"/>: left/right links compare vertical offset first, up/down links compare horizontal offset first.</summary>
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
