using System;
using CradleLoader.Infra;
using nel;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// 一行搜索栏：左边"搜索"标签，中间输入框，右边一段说明文字，外观和模组管理页、设置界面的搜索栏一样。
    /// .cui 的 SearchBar 元素生成的就是它；输入框的内容和右边的文字一般各绑一个视图模型属性（查询串、"找到 N 个"）。
    /// </summary>
    public sealed class CuiSearchBar
    {
        const float LabelWidth = 58f;
        const float StatusWidth = 132f;
        const float FieldHeight = 24f;
        const float LabelSize = 14f;
        const float StatusSize = 12f;
        const float MinFieldWidth = 120f;

        /// <summary>停手 8 帧（约 0.13 秒）就算输入完，连打时不会每个字都触发一次。</summary>
        const int ChangedDelay = 8;

        /// <summary>和界面其余文字同色（原版 UiCFG.P 用的值）。</summary>
        const uint TextColor = 4283780170u;

        /// <summary>说明文字用浅一档的灰（原版置灰标签的颜色）。</summary>
        const uint MutedColor = 4288057994u;

        CuiSearchBar(FillBlock label, LabeledInputField field, FillBlock status)
        {
            Label = label;
            Field = field;
            Status = status;
        }

        /// <summary>左边的"搜索"标签。</summary>
        public FillBlock Label { get; }

        /// <summary>输入框。</summary>
        public LabeledInputField Field { get; }

        /// <summary>右边的说明文字。</summary>
        public FillBlock Status { get; }

        /// <summary>
        /// 在 <paramref name="designer"/> 的新一行放一个搜索栏，放完换行。<paramref name="fieldWidth"/> 不大于 0 时输入框占满标签和说明之间的宽度。
        /// </summary>
        /// <param name="designer">要放搜索栏的窗口或面板。</param>
        /// <param name="name">输入框在窗口里的检索名，标签和说明文字用它加后缀；为空时三个块都由原版按序号起名（列表区里用）。</param>
        /// <param name="hint">右边说明文字的初始内容，可以写 <c>&amp;&amp;key</c>；为 null 或空串时显示"输入关键字筛选"的默认提示。</param>
        /// <param name="fieldWidth">输入框宽，像素；不大于 0 时占满标签和说明之间的宽度。</param>
        public static CuiSearchBar Add(UiBoxDesigner designer, string name, string hint = null, float fieldWidth = 0f)
        {
            if (designer == null)
            {
                throw new ArgumentNullException(nameof(designer));
            }

            designer.Br();
            // 在面板里时改面板自己的对齐（原版 alignx 只改调用者那一行，不转给 CurTab）。
            designer.CurrentAttachTarget.alignx = ALIGN.LEFT;

            // 要在放第一个块之前取：当前行有内容后 use_w 是剩余宽度。
            float inner = designer.use_w;

            bool named = !string.IsNullOrEmpty(name);
            FillBlock label = designer.addP(new DsnDataP(CLAPI.Localization.Text(SearchStrings.Label), false)
            {
                name = named ? name + ":label" : "",
                size = LabelSize,
                alignx = ALIGN.RIGHT,
                aligny = ALIGNY.MIDDLE,
                Col = MTRX.ColTrnsp,
                TxCol = C32.d2c(TextColor),
                swidth = LabelWidth,
                sheight = FieldHeight,
            });

            // 三个块之间的间隔用窗口（或画布、面板）实际的间隔；输入框实际比给的宽度多 InputExtraWidth。
            // 少算任何一点，说明文字都会被原版挤到下一行；再留 1 像素防浮点误差。
            float gap = CuiCanvas.ItemGap(designer);
            float width = fieldWidth > 0f
                ? fieldWidth
                : Math.Max(MinFieldWidth, inner - LabelWidth - StatusWidth - gap * 2f - CLSearchRow.InputExtraWidth - 1f);
            LabeledInputField field = designer.addInput(new DsnDataInput
            {
                name = name ?? "",
                label = "",
                def = "",
                w = width,
                h = FieldHeight,
                size = (int)LabelSize,
                changed_delay_maxt = ChangedDelay,
            });

            // 不能为空：空文字的块没有文字渲染器，之后绑定改不了它。
            string statusText = CLAPI.Localization.Text(string.IsNullOrEmpty(hint) ? SearchStrings.HintGeneric : hint);
            FillBlock status = designer.addP(new DsnDataP(string.IsNullOrEmpty(statusText) ? " " : statusText, false)
            {
                name = named ? name + ":status" : "",
                size = StatusSize,
                alignx = ALIGN.LEFT,
                aligny = ALIGNY.MIDDLE,
                Col = MTRX.ColTrnsp,
                TxCol = C32.d2c(MutedColor),
                swidth = StatusWidth,
                sheight = FieldHeight,
            });

            designer.Br();
            return new CuiSearchBar(label, field, status);
        }
    }
}
