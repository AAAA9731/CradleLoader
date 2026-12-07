using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>Which corner or edge of the canvas a control aligns to: X and Y are the distances from that anchor (measured inward for right and bottom anchors).</summary>
    public enum CuiAnchor
    {
        /// <summary>Align to the canvas's top-left corner: the control is x from the left and y from the top.</summary>
        TopLeft,
        /// <summary>Align to the canvas's top center: the control is centered horizontally, offset by x, and y from the top.</summary>
        Top,
        /// <summary>Align to the canvas's top-right corner: the control is x from the right and y from the top.</summary>
        TopRight,
        /// <summary>Align to the canvas's left center: the control is x from the left, centered vertically, offset by y.</summary>
        Left,
        /// <summary>Align to the canvas's center: the control is centered horizontally and vertically, offset by x and y.</summary>
        Center,
        /// <summary>Align to the canvas's right center: the control is x from the right, centered vertically, offset by y.</summary>
        Right,
        /// <summary>Align to the canvas's bottom-left corner: the control is x from the left and y from the bottom.</summary>
        BottomLeft,
        /// <summary>Align to the canvas's bottom center: the control is centered horizontally, offset by x, and y from the bottom.</summary>
        Bottom,
        /// <summary>Align to the canvas's bottom-right corner: the control is x from the right and y from the bottom.</summary>
        BottomRight,
    }

    /// <summary>
    /// Canvas: a fixed-size area embedded in a flow window whose controls are placed by coordinates instead of the game's left-to-right, row-by-row layout.
    /// Usage: open a canvas with <see cref="Begin"/>, call <see cref="At"/> before each control to record its position, then <c>designer.addP</c>, <c>addButton</c>… as usual, and finally <see cref="End"/>.
    /// Controls are still built by the game, so name lookup, values, bindings and visibility work as before; only "where it goes" becomes the recorded coordinates, which also hold after a visibility change relays out.
    /// </summary>
    /// <remarks>
    /// Coordinates are pixels, origin at the canvas's top-left, y downward. Some game controls consist of several blocks (for example the slider with value box addSliderCT);
    /// the recorded position goes to the first block and the control's later blocks follow to the right (top-aligned, <see cref="ChainGap"/> apart), as the game lays them out in a row;
    /// the rule is "blocks added after an At and before the next At chain to the right". Blocks added before any At in the canvas flow from the top-left like the game's layout.
    /// Do not change row alignment (alignx) inside a canvas: the game's end-of-row alignment adjustment moves controls in the same row.
    /// <para>
    /// Stacking: among overlapping blocks the later one is in front (at <see cref="End"/>, a later block is moved in front of the earlier blocks it overlaps, including their nested content,
    /// by at most <see cref="MaxLift"/>); non-overlapping blocks stay put. For an area inside the canvas laid out in rows, use <see cref="BeginPanel"/> (a flow panel that can hold lists).
    /// </para>
    /// </remarks>
    public static class CuiCanvas
    {
        /// <summary>
        /// Gap in pixels between the blocks of one control chained to the right. Same as the gap between blocks in a window (the default of the game's Designer.item_margin_x_px),
        /// so a slider with value box or a search bar looks the same in a canvas as in a flow, and the editor previews with the same gap.
        /// </summary>
        internal const float ChainGap = 14f;

        /// <summary>Spacing between overlapping blocks: the later block sits this much in front of the frontmost content of the earlier block.</summary>
        internal const float LayerGap = 0.004f;

        /// <summary>How far in front of the bottom layer a canvas block can go at most: however deep the stacking, it stays within 0.05 in front of the window and never covers the dialog (UiDepth.CuiDialogLift).</summary>
        internal const float MaxLift = 0.04f;

        /// <summary>The z the game gives a placed block (the default shift_z of Designer.addItem); this is the bottom layer.</summary>
        const float BaseDepth = -0.01f;

        /// <summary>Spacing between controls in a flow panel, same as a window (defaults of the game's Designer.item_margin_x_px_ and item_margin_y_px_).</summary>
        internal const float PanelItemMarginX = 14f;

        internal const float PanelItemMarginY = 18f;

        static readonly ConditionalWeakTable<DesignerRow, State> states = new ConditionalWeakTable<DesignerRow, State>();

        /// <summary>Lookups on each placement are only needed once a canvas has been built; most UIs have no canvas.</summary>
        static bool anyCanvas;

        /// <summary>
        /// Opens a <paramref name="width"/>×<paramref name="height"/> canvas at the current position of <paramref name="designer"/>; controls added to the designer go into this canvas until <see cref="End"/>.
        /// The canvas itself takes one block's place in the flow, with line breaks around it as usual; opened inside another canvas, it is a block of that canvas (record its position with <see cref="At"/> first).
        /// </summary>
        /// <param name="designer">The Designer to place the canvas in.</param>
        /// <param name="name">The canvas's lookup name in the window; must be unique within the window.</param>
        /// <param name="width">Canvas width in pixels; must be greater than 0.</param>
        /// <param name="height">Canvas height in pixels; must be greater than 0.</param>
        /// <param name="scroll">Scrollable when content exceeds the canvas height; the scroll range extends to the lowest control.</param>
        /// <returns>The canvas's own sub-panel (a game Designer).</returns>
        public static Designer Begin(Designer designer, string name, float width, float height, bool scroll = false)
        {
            if (designer == null)
            {
                throw new ArgumentNullException(nameof(designer));
            }

            if (width <= 0f || height <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "A canvas needs a positive width and height.");
            }

            // Open inside the innermost panel still open: the game's addTab ends an already-open sub-panel first, so nesting only works by opening on the innermost one.
            Designer tab = Innermost(designer).addTab(name, width, height, width, height, scroll);

            // The game's sub-panel (Small) leaves a 4×2 margin around and gaps between controls; a canvas wants its coordinate origin at the top-left, so all are zeroed. Must be set before init, which hands them to the row manager.
            tab.margin_in_lr = 0f;
            tab.margin_in_tb = 0f;
            tab.item_margin_x_px = 0f;
            tab.item_margin_y_px = 0f;
            tab.alignx = ALIGN.LEFT;
            tab.init();

            states.Add(tab.Row, new State(tab.inh));
            anyCanvas = true;
            return tab;
        }

        /// <summary>
        /// Lays out the whole window by coordinates: controls added directly to <paramref name="window"/> afterwards go to the positions recorded with <see cref="At"/> (origin at the window content area's top-left)
        /// instead of left to right; canvases and panels can still be opened inside. This is what Layout="Canvas" on a Window in .cui generates; call <see cref="EndWindow"/> when done.
        /// In a scrollable window, anchors are computed from the visible area and the scroll range extends to the lowest control.
        /// </summary>
        public static void BeginWindow(Designer window)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }

            window.checkInit();
            window.alignx = ALIGN.LEFT;

            // When the same window is rebuilt (built again after Clear) the row manager is the same one: switch to fresh state and drop all old records.
            states.Remove(window.Row);
            states.Add(window.Row, new State(window.inh));
            anyCanvas = true;
        }

        /// <summary>
        /// Removes the canvas record from <paramref name="designer"/>. Call when the window is reused for other content (all ESC menu categories share one content area),
        /// otherwise blocks the game adds later would also be laid out by canvas rules.
        /// </summary>
        internal static void Forget(Designer designer)
        {
            if (designer?.Row != null)
            {
                states.Remove(designer.Row);
            }
        }

        /// <summary>Finishes a window laid out by coordinates: layers its controls by overlap (later in front), same as <see cref="End"/>.</summary>
        public static void EndWindow(Designer window)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }

            if (window.Row != null && states.TryGetValue(window.Row, out State state))
            {
                ApplyLayers(state);
            }
        }

        /// <summary>
        /// Opens a flow panel in a canvas: it goes at the position recorded with <see cref="At"/> (At first, then BeginPanel), and its controls flow left to right, row by row as in the game; put list areas here.
        /// It can also be opened directly in a flow window, as a fixed-size sub-panel. End it with <see cref="End"/>.
        /// </summary>
        /// <param name="designer">The Designer to place the panel in.</param>
        /// <param name="name">The panel's lookup name in the window; must be unique within the window.</param>
        /// <param name="width">Panel width in pixels; must be greater than 0.</param>
        /// <param name="height">Panel height in pixels; must be greater than 0.</param>
        /// <param name="scroll">Scrollable when content exceeds the panel height.</param>
        /// <returns>The panel's own sub-panel (a game Designer).</returns>
        public static Designer BeginPanel(Designer designer, string name, float width, float height, bool scroll = false)
        {
            if (designer == null)
            {
                throw new ArgumentNullException(nameof(designer));
            }

            if (width <= 0f || height <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "A panel needs a positive width and height.");
            }

            Designer tab = Innermost(designer).addTab(name, width, height, width, height, scroll);

            // No margin around, so content starts at the panel's top-left and matches the boxes drawn in canvases and the editor; spacing between controls matches a window (the game's Designer defaults,
            // 14 horizontal, 18 vertical; the sub-panel Small() changes them to 4 and 6), and the editor previews with the same spacing.
            tab.margin_in_lr = 0f;
            tab.margin_in_tb = 0f;
            tab.item_margin_x_px = PanelItemMarginX;
            tab.item_margin_y_px = PanelItemMarginY;
            tab.alignx = ALIGN.LEFT;
            tab.init();
            return tab;
        }

        /// <summary>
        /// Ends the innermost open canvas or flow panel; later controls go back to the enclosing level. Keeps the size given to Begin, not resized to content.
        /// Ending a canvas stacks its overlapping blocks front to back (later in front).
        /// </summary>
        /// <exception cref="InvalidOperationException">No canvas or panel is open.</exception>
        public static void End(Designer designer)
        {
            if (designer == null)
            {
                throw new ArgumentNullException(nameof(designer));
            }

            Designer tab = Innermost(designer);
            Designer parent = tab.TabParentDesigner;
            if (tab == designer || parent == null)
            {
                throw new InvalidOperationException("CuiCanvas.End has no open canvas or panel to end.");
            }

            if (tab.Row != null && states.TryGetValue(tab.Row, out State state))
            {
                ApplyLayers(state);
            }

            // Placed as one block in the enclosing level; its size is not trimmed to content.
            parent.endTab(extend_by_using_size: false);
        }

        /// <summary>
        /// Stacks overlapping blocks in placement order: a block goes <see cref="LayerGap"/> in front of the frontmost content of the earlier blocks it overlaps; a block overlapping nothing stays on the bottom layer.
        /// The game gives every block the same z (which draws in front is undefined); controls in nested panels sit further forward than the panel (the game moves 0.01 forward per level), so the actual frontmost content is used.
        /// Relayout (visibility changes) only changes x and y, not z, so this is done once when the canvas ends.
        /// </summary>
        static void ApplyLayers(State state)
        {
            int count = state.Order.Count;
            var fronts = new float[count];
            for (int i = 0; i < count; i++)
            {
                Rect rect = state.Order[i].Rect;
                float z = BaseDepth;
                for (int j = 0; j < i; j++)
                {
                    if (rect.Overlaps(state.Order[j].Rect))
                    {
                        z = Math.Min(z, fronts[j] - LayerGap);
                    }
                }

                z = Math.Max(z, BaseDepth - MaxLift);
                fronts[i] = z;
                Transform transform = state.Order[i].Block.getTransform();
                if (transform != null)
                {
                    IN.setZ(transform, z);
                    fronts[i] = z + InnerDepth(transform);
                }
            }
        }

        // How far in front of the block itself its content (controls in nested panels, parts of a button) reaches at most (≤ 0).
        static float InnerDepth(Transform transform)
        {
            float own = transform.position.z;
            float front = own;
            foreach (Transform child in transform.GetComponentsInChildren<Transform>(true))
            {
                front = Math.Min(front, child.position.z);
            }

            return front - own;
        }

        /// <summary>Records the position of the next control placed in the current canvas.</summary>
        /// <param name="designer">The Designer holding the canvas, i.e. the one passed to or returned by <see cref="Begin"/>.</param>
        /// <param name="x">Horizontal distance from the anchor in pixels. Positive is rightward for left and center anchors, leftward for right anchors.</param>
        /// <param name="y">Vertical distance from the anchor in pixels. Positive is downward for top and center anchors, upward for bottom anchors.</param>
        /// <param name="anchor">Which corner or edge of the canvas the control aligns to; top-left by default.</param>
        /// <exception cref="InvalidOperationException">Not between <see cref="Begin"/> and <see cref="End"/>.</exception>
        public static void At(Designer designer, float x, float y, CuiAnchor anchor = CuiAnchor.TopLeft)
        {
            if (designer == null)
            {
                throw new ArgumentNullException(nameof(designer));
            }

            State state = Current(designer)
                ?? throw new InvalidOperationException("CuiCanvas.At must be called between CuiCanvas.Begin and CuiCanvas.End.");
            state.Pending = new Placement(x, y, anchor);
        }

        /// <summary>
        /// Horizontal gap between the next blocks placed in <paramref name="designer"/>: <see cref="ChainGap"/> in a canvas,
        /// the innermost panel's item_margin_x_px in a flow. Controls made of several blocks in a row, such as the search bar, compute their width from it so they are not pushed to the next row.
        /// </summary>
        internal static float ItemGap(Designer designer)
        {
            Designer innermost = Innermost(designer);
            return innermost.Row != null && states.TryGetValue(innermost.Row, out _) ? ChainGap : innermost.item_margin_x_px;
        }

        /// <summary>When the game adds a control to a designer, it actually goes into the innermost open sub-panel.</summary>
        static Designer Innermost(Designer designer)
        {
            while (designer.CurTab != null)
            {
                designer = designer.CurTab;
            }

            return designer;
        }

        static State Current(Designer designer)
        {
            designer = Innermost(designer);
            return designer.Row != null && states.TryGetValue(designer.Row, out State state) ? state : null;
        }

        /// <summary>
        /// Called by <see cref="Patch_DesignerRow_Add_Canvas"/> when the game puts a block into the current row: a block with a recorded position in a canvas is placed by coordinates; returns true when placed.
        /// On first placement the position recorded with <see cref="At"/> is taken and stored on the block; later relayouts (visibility changes) put it back there.
        /// </summary>
        internal static bool TryPlace(DesignerRow row, IDesignerBlock block, float width, float height)
        {
            if (!anyCanvas || !states.TryGetValue(row, out State state))
            {
                return false;
            }

            Transform transform = block.getTransform();
            if (transform == null)
            {
                return false;
            }

            Placement placement;
            bool isNew = false;
            if (state.Placements.TryGetValue(block, out placement))
            {
                // Relayout: put back at the position stored on first placement; the chain position is not touched.
            }
            else if (state.Pending is Placement pending)
            {
                placement = pending;
                state.Pending = null;
                isNew = true;
            }
            else if (state.Chain is Placement chain)
            {
                // A later block of the same control: chained to the right of the previous block, top-aligned (converted to an absolute top-left position; the canvas size is unchanged).
                placement = chain;
                isNew = true;
            }
            else
            {
                return false;
            }

            (float left, float top) = placement.TopLeft(row.bounds_w_px, state.Height, width, height);
            if (isNew)
            {
                state.Placements[block] = placement;
                state.Order.Add(new Placed(block, new Rect(left, top, width, height)));
                state.Chain = new Placement(left + width + ChainGap, top, CuiAnchor.TopLeft);
            }

            transform.SetParent(row.Trs, worldPositionStays: false);
            IN.PosP2(transform, left + width / 2f, -(top + height / 2f));

            // Content size (scroll range, sub-panel usage) extends to the rightmost and lowest control. The game places hidden blocks too and then rolls back the row state, so hidden blocks do not enlarge it.
            row.putted_w = Mathf.Max(row.putted_w, left + width);
            row.putted_h = Mathf.Max(row.putted_h, top + height);
            return true;
        }

        sealed class State
        {
            internal State(float height)
            {
                Height = height;
            }

            /// <summary>Height of the canvas content area (for bottom and center anchors); the width is the row manager's width.</summary>
            internal float Height { get; }

            internal Placement? Pending { get; set; }

            /// <summary>Where the next block without a recorded position goes (right of the previous block); null before any recorded block has been placed.</summary>
            internal Placement? Chain { get; set; }

            /// <summary>The recorded position of each block; relayout puts blocks back there.</summary>
            internal Dictionary<IDesignerBlock, Placement> Placements { get; } = new Dictionary<IDesignerBlock, Placement>();

            /// <summary>Each block and the area it took on first placement, in placement order (for layering; Overlaps does not count merely touching edges).</summary>
            internal List<Placed> Order { get; } = new List<Placed>();
        }

        readonly struct Placed
        {
            internal Placed(IDesignerBlock block, Rect rect)
            {
                Block = block;
                Rect = rect;
            }

            internal IDesignerBlock Block { get; }

            internal Rect Rect { get; }
        }

        readonly struct Placement
        {
            internal Placement(float x, float y, CuiAnchor anchor)
            {
                X = x;
                Y = y;
                Anchor = anchor;
            }

            internal float X { get; }

            internal float Y { get; }

            internal CuiAnchor Anchor { get; }

            /// <summary>Converts by anchor to the distance from the canvas's top-left to the block's top-left.</summary>
            internal (float Left, float Top) TopLeft(float canvasWidth, float canvasHeight, float width, float height)
            {
                float left = Anchor switch
                {
                    CuiAnchor.Top or CuiAnchor.Center or CuiAnchor.Bottom => (canvasWidth - width) / 2f + X,
                    CuiAnchor.TopRight or CuiAnchor.Right or CuiAnchor.BottomRight => canvasWidth - width - X,
                    _ => X,
                };
                float top = Anchor switch
                {
                    CuiAnchor.Left or CuiAnchor.Center or CuiAnchor.Right => (canvasHeight - height) / 2f + Y,
                    CuiAnchor.BottomLeft or CuiAnchor.Bottom or CuiAnchor.BottomRight => canvasHeight - height - Y,
                    _ => Y,
                };
                return (left, top);
            }
        }
    }

    /// <summary>The game putting a block into the current row: blocks with a recorded position in a canvas are placed by coordinates instead.</summary>
    [HarmonyPatch(typeof(DesignerRow), nameof(DesignerRow.Add), new[] { typeof(IDesignerBlock), typeof(float), typeof(float) })]
    internal static class Patch_DesignerRow_Add_Canvas
    {
        [HarmonyPrefix]
        private static bool Prefix(DesignerRow __instance, IDesignerBlock Blk, float swidth, float sheight, ref DesignerRow __result)
        {
            if (!CuiCanvas.TryPlace(__instance, Blk, swidth, sheight))
            {
                return true;
            }

            __result = __instance;
            return false;
        }
    }
}
