using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>画布里控件按哪个角或边对齐：X、Y 是离这个锚点的距离（右、下锚点时往里算）。</summary>
    public enum CuiAnchor
    {
        /// <summary>对齐画布左上角：控件离左边 x、离上边 y。</summary>
        TopLeft,
        /// <summary>对齐画布上边中点：控件水平居中后偏移 x、离上边 y。</summary>
        Top,
        /// <summary>对齐画布右上角：控件离右边 x、离上边 y。</summary>
        TopRight,
        /// <summary>对齐画布左边中点：控件离左边 x、竖直居中后偏移 y。</summary>
        Left,
        /// <summary>对齐画布中心：控件水平、竖直都居中后偏移 x、y。</summary>
        Center,
        /// <summary>对齐画布右边中点：控件离右边 x、竖直居中后偏移 y。</summary>
        Right,
        /// <summary>对齐画布左下角：控件离左边 x、离下边 y。</summary>
        BottomLeft,
        /// <summary>对齐画布下边中点：控件水平居中后偏移 x、离下边 y。</summary>
        Bottom,
        /// <summary>对齐画布右下角：控件离右边 x、离下边 y。</summary>
        BottomRight,
    }

    /// <summary>
    /// 画布：嵌在流式窗口里的一块固定大小的区域，里面的控件按坐标放，而不是原版的从左往右、一行一行排。
    /// 用法：<see cref="Begin"/> 开一块画布，每个控件放之前调一次 <see cref="At"/> 登记位置，再照常 <c>designer.addP</c>、<c>addButton</c>……，最后 <see cref="End"/>。
    /// 控件仍由原版建，名字查找、数值、绑定、显隐都照旧；只有"放在哪"换成了登记的坐标，显隐切换重排后也回到原处。
    /// </summary>
    /// <remarks>
    /// 坐标单位是像素，原点在画布左上角，y 向下。有的原版控件由几个块组成（比如带数值框的滑条 addSliderCT），
    /// 登记的位置给第一个块，同一个控件后面的块紧接着往右放（上边对齐，间隔 <see cref="ChainGap"/>），和原版在一行里的排法一样；
    /// 规则是"At 之后、下一个 At 之前放进来的块依次往右接"。画布里一个 At 都还没调过时放进来的块按原版流式从左上角排。
    /// 画布里不要改行对齐（alignx），原版行尾的对齐调整会挪动同一行的控件。
    /// <para>
    /// 叠放：互相重叠的块后放的在前（<see cref="End"/> 时把后放的块挪到和它重叠的先放的块（连同里面嵌套的内容）前面，
    /// 最多往前 <see cref="MaxLift"/>）；不重叠的块不动。画布里要按行排的一块区域用 <see cref="BeginPanel"/>（流式面板，里面可以放列表）。
    /// </para>
    /// </remarks>
    public static class CuiCanvas
    {
        /// <summary>
        /// 同一个控件的几个块之间、往右接着放时的间隔，像素。和窗口里块之间的间隔一样（原版 Designer.item_margin_x_px 的默认值），
        /// 带数值框的滑条、搜索栏在画布里和在流式里长得一样，编辑器也按同一个间隔预览。
        /// </summary>
        internal const float ChainGap = 14f;

        /// <summary>重叠的块之间隔多远：后放的块在先放的块最前面的内容再往前这么多。</summary>
        internal const float LayerGap = 0.004f;

        /// <summary>画布里的块最多比最底层往前多少：画布再怎么叠也在窗口往前 0.05 以内，盖不过确认框（UiDepth.CuiDialogLift）。</summary>
        internal const float MaxLift = 0.04f;

        /// <summary>原版放块时给的 z（Designer.addItem 的默认 shift_z）；最底层就是它。</summary>
        const float BaseDepth = -0.01f;

        /// <summary>流式面板里控件之间的间隔，同窗口（原版 Designer.item_margin_x_px_、item_margin_y_px_ 的默认值）。</summary>
        internal const float PanelItemMarginX = 14f;

        internal const float PanelItemMarginY = 18f;

        static readonly ConditionalWeakTable<DesignerRow, State> states = new ConditionalWeakTable<DesignerRow, State>();

        /// <summary>建过画布才需要在每次放置时查表；绝大多数界面一块画布也没有。</summary>
        static bool anyCanvas;

        /// <summary>
        /// 在 <paramref name="designer"/> 当前位置开一块 <paramref name="width"/>×<paramref name="height"/> 的画布，之后放进 designer 的控件都进这块画布，直到 <see cref="End"/>。
        /// 画布本身在流式里占一个块的位置，前后照常换行；在另一块画布里开时，它就是那块画布里的一个块（先 <see cref="At"/> 登记它的位置）。
        /// </summary>
        /// <param name="designer">要放画布的 Designer。</param>
        /// <param name="name">画布在窗口里的检索名，同一个窗口里不能重复。</param>
        /// <param name="width">画布宽，像素，必须大于 0。</param>
        /// <param name="height">画布高，像素，必须大于 0。</param>
        /// <param name="scroll">内容超出画布高度时可以滚动；滚动范围取最靠下的控件。</param>
        /// <returns>画布自己的子面板（原版 Designer）。</returns>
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

            // 开在最里层还开着的面板里：原版 addTab 遇到已经开着的子面板会先把它结束掉，所以要在最里层那个上面开，才能嵌套。
            Designer tab = Innermost(designer).addTab(name, width, height, width, height, scroll);

            // 原版子面板（Small）四周留 4×2 的边距、控件之间留空隙；画布要坐标原点就是左上角，全部清零。须在 init 之前设，init 时才交给行管理器。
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
        /// 让整个窗口按坐标放：之后直接放进 <paramref name="window"/> 的控件都按 <see cref="At"/> 登记的位置放（原点是窗口内容区左上角），
        /// 不再从左往右排；画布、面板照样可以开在里面。.cui 里 Window 的 Layout="Canvas" 生成的就是它，放完调 <see cref="EndWindow"/>。
        /// 可滚动的窗口：锚点按可见区域算，滚动范围取最靠下的控件。
        /// </summary>
        public static void BeginWindow(Designer window)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }

            window.checkInit();
            window.alignx = ALIGN.LEFT;

            // 同一个窗口重建（Clear 之后再建）时行管理器还是原来那个：换一份新的状态，旧的登记都不要了。
            states.Remove(window.Row);
            states.Add(window.Row, new State(window.inh));
            anyCanvas = true;
        }

        /// <summary>
        /// 去掉 <paramref name="designer"/> 上的画布登记。窗口被别的内容复用时调用（ESC 菜单所有分类共用一个内容区），
        /// 不然之后原版放进来的块也会按画布规则排。
        /// </summary>
        internal static void Forget(Designer designer)
        {
            if (designer?.Row != null)
            {
                states.Remove(designer.Row);
            }
        }

        /// <summary>整窗按坐标放的窗口放完了：按重叠关系给控件分层（后放的在前），同 <see cref="End"/>。</summary>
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
        /// 在画布里开一块流式面板：它在画布里按 <see cref="At"/> 登记的位置放（先 At 再 BeginPanel），里面的控件照原版从左往右、一行一行排，列表区放在这里面。
        /// 在流式窗口里直接开也行，就是一块固定大小的子面板。用 <see cref="End"/> 结束。
        /// </summary>
        /// <param name="designer">要放面板的 Designer。</param>
        /// <param name="name">面板在窗口里的检索名，同一个窗口里不能重复。</param>
        /// <param name="width">面板宽，像素，必须大于 0。</param>
        /// <param name="height">面板高，像素，必须大于 0。</param>
        /// <param name="scroll">内容超出面板高度时可以滚动。</param>
        /// <returns>面板自己的子面板（原版 Designer）。</returns>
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

            // 四周不留边，内容从面板左上角排起，和画布、编辑器里画的框对得上；控件之间的间隔和窗口一样（原版 Designer 的默认值，
            // 左右 14、上下 18；子面板 Small() 会改成 4、6），编辑器按同一套间隔预览。
            tab.margin_in_lr = 0f;
            tab.margin_in_tb = 0f;
            tab.item_margin_x_px = PanelItemMarginX;
            tab.item_margin_y_px = PanelItemMarginY;
            tab.alignx = ALIGN.LEFT;
            tab.init();
            return tab;
        }

        /// <summary>
        /// 结束最里层还开着的画布或流式面板，之后的控件回到它外面那一层。保持 Begin 时的大小，不按内容缩放。
        /// 结束画布时按重叠关系把里面的块前后叠好（后放的在前）。
        /// </summary>
        /// <exception cref="InvalidOperationException">没有开着的画布或面板。</exception>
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

            // 作为一个块放进外面那一层；不按内容裁剪大小。
            parent.endTab(extend_by_using_size: false);
        }

        /// <summary>
        /// 按放的先后把重叠的块叠好：一个块放在和它重叠的、先放的块最前面的内容再往前 <see cref="LayerGap"/>，不和谁重叠就在最底层。
        /// 原版所有块的 z 都一样（谁画在前面不确定）；嵌套面板里的控件比面板本身还往前（原版每套一层往前 0.01），所以按实际最前面的内容算。
        /// 重排（显隐切换）只改 x、y，不动 z，所以只在结束画布时做一次。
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

        // 块里的内容（嵌套面板里的控件、按钮的各个部分）最前面比块本身往前多少（≤ 0）。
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

        /// <summary>登记下一个放进当前画布的控件的位置。</summary>
        /// <param name="designer">画布所在的 Designer，即 <see cref="Begin"/> 传入或返回的那个。</param>
        /// <param name="x">离锚点的水平距离，像素。左、中锚点往右为正，右锚点往左为正。</param>
        /// <param name="y">离锚点的竖直距离，像素。上、中锚点往下为正，下锚点往上为正。</param>
        /// <param name="anchor">控件按画布的哪个角或边对齐，缺省左上角。</param>
        /// <exception cref="InvalidOperationException">不在 <see cref="Begin"/> 和 <see cref="End"/> 之间。</exception>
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
        /// 接下来放进 <paramref name="designer"/> 的块之间的横向间隔：在画布里是 <see cref="ChainGap"/>，
        /// 在流式里是最里层面板的 item_margin_x_px。搜索栏这种几个块凑成一行的控件按它算宽度，才不会被挤到下一行。
        /// </summary>
        internal static float ItemGap(Designer designer)
        {
            Designer innermost = Innermost(designer);
            return innermost.Row != null && states.TryGetValue(innermost.Row, out _) ? ChainGap : innermost.item_margin_x_px;
        }

        /// <summary>原版往 designer 里放控件时，实际进的是最里层还开着的子面板。</summary>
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
        /// 由 <see cref="Patch_DesignerRow_Add_Canvas"/> 在原版"把块放进当前行"时调用：画布里登记过位置的块按坐标放，返回 true 表示已经放好。
        /// 第一次放时取 <see cref="At"/> 登记的位置并记在块上；之后重排（显隐切换）时按记下的位置放回。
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
                // 重排：按第一次放时记下的位置放回，不动接续位置。
            }
            else if (state.Pending is Placement pending)
            {
                placement = pending;
                state.Pending = null;
                isNew = true;
            }
            else if (state.Chain is Placement chain)
            {
                // 同一个控件后面的块：接在上一个块右边，上边对齐（换算成左上角锚点的绝对位置，画布大小不变）。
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

            // 内容尺寸（滚动范围、子面板用量）取最靠右、最靠下的控件。原版把藏起来的块也放一遍再整体回退行状态，所以藏起来的块不会撑大范围。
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

            /// <summary>画布内容区的高度（下、中锚点用）；宽度取行管理器的宽度。</summary>
            internal float Height { get; }

            internal Placement? Pending { get; set; }

            /// <summary>下一个没登记位置的块接在哪（上一个块的右边）；还没放过登记的块时为 null。</summary>
            internal Placement? Chain { get; set; }

            /// <summary>每个块登记的位置；重排时按它放回。</summary>
            internal Dictionary<IDesignerBlock, Placement> Placements { get; } = new Dictionary<IDesignerBlock, Placement>();

            /// <summary>按放的先后记下每个块和它第一次放时占的区域（分层用；Overlaps 不算只碰到边）。</summary>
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

            /// <summary>按锚点换算出块左上角离画布左上角的距离。</summary>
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

    /// <summary>原版"把块放进当前行"：画布里登记过位置的块改为按坐标放。</summary>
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
