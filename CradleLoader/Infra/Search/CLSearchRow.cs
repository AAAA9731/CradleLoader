using System;
using CradleLoader.Localization;
using XX;

namespace CradleLoader.Infra
{
    /// <summary>
    /// A search bar row in the settings UI: label + input field + status text on the right; input is debounced through <c>fnChangedDelay</c>. Looks the same as CUI's <see cref="UI.CuiSearchBar"/>.
    /// Do not rebuild the containing designer in the filter callback, as that destroys the control being typed in; only change things in place (the settings UI strikes entries out: grey label, locked control).
    /// </summary>
    internal sealed class CLSearchRow
    {
        const float LabelWidth = 58f;
        const float StatusWidth = 132f;
        const float FieldHeight = 24f;
        const float LabelSize = 14f;
        const float StatusSize = 12f;

        /// <summary>
        /// How much wider than its given w a vanilla input field (LabeledInputField) actually is (measured in game: 10 pixels with an empty label).
        /// The search bar subtracts it when computing the input width from "label + gap + input + gap + status text = one full row"; otherwise the status text wraps to the next line.
        /// </summary>
        internal const float InputExtraWidth = 10f;

        /// <summary>Minimum input field width however tight; when the box is too narrow, the status text gets pushed out instead.</summary>
        const float MinFieldWidth = 120f;

        /// <summary>Frames to wait after typing stops before actually filtering. 8 frames ≈ 0.13 seconds, so fast typing does not relayout on every character.</summary>
        const int ChangedDelay = 8;

        /// <summary>Same color as the rest of the UI text (the value the game's <c>UiCFG.P</c> uses).</summary>
        const uint TextColor = 4283780170u;

        /// <summary>Status text uses a lighter grey to separate it from the label; the value is the game's greyed-out label color.</summary>
        const uint MutedColor = 4288057994u;

        readonly string name;
        readonly string hintKey;
        readonly Func<string, int> onQuery;

        LabeledInputField field;
        FillBlock status;
        int matchCount;

        /// <param name="name">Registration name of the control in the designer, with a <c>plrs:</c> prefix to avoid clashing with vanilla lookup names.</param>
        /// <param name="hintKey">Hint shown on the right while the box is empty; use a constant from <see cref="SearchStrings"/>.</param>
        /// <param name="onQuery">Called when the query changes; returns the number of matches (for the status text) and does the actual filtering.</param>
        internal CLSearchRow(string name, string hintKey, Func<string, int> onQuery)
        {
            this.name = name;
            this.hintKey = hintKey;
            this.onQuery = onQuery;
        }

        /// <summary>Current query (raw input, not tokenized). An empty string means no filter.</summary>
        internal string Query { get; private set; } = "";

        /// <summary>Draws the search bar into <paramref name="box"/> (must already be <c>init()</c>-ed); when the UI is rebuilt just draw again, and <see cref="Query"/> carries over into the new input field.</summary>
        internal void Build(Designer box)
        {
            // The previous controls went away with the old designer; release them before drawing so an exception midway leaves no dangling references.
            field = null;
            status = null;

            box.alignx = ALIGN.LEFT;

            // Must be read before placing the first block: once the current row has content, use_w returns the remaining width, not the box's full inner width.
            float inner = box.use_w;

            box.addP(new DsnDataP(CLAPI.Localization.Text(SearchStrings.Label), false)
            {
                name = name + ":label",
                size = LabelSize,
                alignx = ALIGN.RIGHT,
                aligny = ALIGNY.MIDDLE,
                Col = MTRX.ColTrnsp,
                TxCol = C32.d2c(TextColor),
                swidth = LabelWidth,
                sheight = FieldHeight,
            });

            // The gap between blocks uses this panel's actual gap (14 by default in vanilla windows), minus the input field's extra width, leaving 1 pixel against float error.
            float gap = UI.CuiCanvas.ItemGap(box);
            float width = Math.Max(MinFieldWidth, inner - LabelWidth - StatusWidth - gap * 2f - InputExtraWidth - 1f);

            field = box.addInput(new DsnDataInput
            {
                name = name,
                label = "",
                def = Query,
                w = width,
                h = FieldHeight,
                size = (int)LabelSize,
                changed_delay_maxt = ChangedDelay,
                fnChangedDelay = fld =>
                {
                    Apply(fld.text);
                    return true;
                },
            });

            status = box.addP(new DsnDataP(StatusText(), false)
            {
                name = name + ":status",
                size = StatusSize,
                alignx = ALIGN.LEFT,
                aligny = ALIGNY.MIDDLE,
                Col = MTRX.ColTrnsp,
                TxCol = C32.d2c(MutedColor),
                swidth = StatusWidth,
                sheight = FieldHeight,
            });

            box.Br();
        }

        /// <summary>Filters by <paramref name="query"/> and refreshes the status text.</summary>
        internal void Apply(string query)
        {
            Query = query ?? "";
            matchCount = onQuery(Query);
            FineStatus();
        }

        /// <summary>Clears the search and undoes the filter; called when the UI closes, so the next open does not face a half-filtered list.</summary>
        internal void Reset()
        {
            if (Query.Length == 0)
            {
                return;
            }

            // Unity's fake null: the control may have been destroyed with the designer, so use != null to go through the overload.
            if (field != null)
            {
                // call_changed_delay: false: a value set by code need not loop back through the callback; Apply undoes the filter directly.
                field.setValue("", call_changed_delay: false);
            }

            Apply("");
        }

        /// <summary>The whole UI is gone: release control references so fields do not hold destroyed objects.</summary>
        internal void Forget()
        {
            field = null;
            status = null;
        }

        void FineStatus()
        {
            if (status != null)
            {
                status.text_content = StatusText();
            }
        }

        /// <summary>The text right of the input field: a hint when empty, the match count when there is input.</summary>
        string StatusText()
        {
            if (Query.Length == 0)
            {
                return CLAPI.Localization.Text(hintKey);
            }

            if (matchCount == 0)
            {
                return CLAPI.Localization.Text(SearchStrings.NoResult);
            }

            return string.Format(CLAPI.Localization.Text(SearchStrings.Result), matchCount);
        }
    }
}
