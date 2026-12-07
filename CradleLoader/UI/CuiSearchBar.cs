using System;
using CradleLoader.Infra;
using nel;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// A search bar row: a "Search" label on the left, an input field in the middle and a status text on the right, looking like the search bars of the mod manager and the settings screen.
    /// This is what the .cui SearchBar element generates; the input field content and the right-hand text are usually each bound to a view model property (query string, "N found").
    /// </summary>
    public sealed class CuiSearchBar
    {
        const float LabelWidth = 58f;
        const float StatusWidth = 132f;
        const float FieldHeight = 24f;
        const float LabelSize = 14f;
        const float StatusSize = 12f;
        const float MinFieldWidth = 120f;

        /// <summary>Input counts as finished after an 8-frame pause (about 0.13 s), so fast typing does not trigger once per character.</summary>
        const int ChangedDelay = 8;

        /// <summary>Same color as the rest of the UI text (the value used by the game's UiCFG.P).</summary>
        const uint TextColor = 4283780170u;

        /// <summary>The status text uses a lighter gray (the game's grayed-out label color).</summary>
        const uint MutedColor = 4288057994u;

        CuiSearchBar(FillBlock label, LabeledInputField field, FillBlock status)
        {
            Label = label;
            Field = field;
            Status = status;
        }

        /// <summary>The "Search" label on the left.</summary>
        public FillBlock Label { get; }

        /// <summary>The input field.</summary>
        public LabeledInputField Field { get; }

        /// <summary>The status text on the right.</summary>
        public FillBlock Status { get; }

        /// <summary>
        /// Places a search bar on a new row of <paramref name="designer"/> and breaks the line after it. When <paramref name="fieldWidth"/> is not greater than 0, the input field fills the width between the label and the status text.
        /// </summary>
        /// <param name="designer">The window or panel to place the search bar in.</param>
        /// <param name="name">The input field's lookup name in the window; the label and status text use it with a suffix. When empty, the game names all three blocks by index (for list areas).</param>
        /// <param name="hint">Initial content of the status text on the right; may be <c>&amp;&amp;key</c>. When null or empty, shows the default "type keywords to filter" hint.</param>
        /// <param name="fieldWidth">Input field width in pixels; when not greater than 0, fills the width between the label and the status text.</param>
        public static CuiSearchBar Add(UiBoxDesigner designer, string name, string hint = null, float fieldWidth = 0f)
        {
            if (designer == null)
            {
                throw new ArgumentNullException(nameof(designer));
            }

            designer.Br();
            // Inside a panel, change the panel's own alignment (the game's alignx only changes the caller's row and is not forwarded to CurTab).
            designer.CurrentAttachTarget.alignx = ALIGN.LEFT;

            // Must be read before placing the first block: once the current row has content, use_w is the remaining width.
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

            // Gaps between the three blocks use the window's (or canvas's, panel's) actual gap; the input field is actually InputExtraWidth wider than given.
            // Undercounting anything pushes the status text to the next row; 1 extra pixel guards against floating-point error.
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

            // Must not be empty: a block with empty text has no text renderer, and bindings cannot change it later.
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
