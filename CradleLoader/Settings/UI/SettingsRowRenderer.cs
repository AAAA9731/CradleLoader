using System;
using nel;
using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// Draws a <see cref="SettingDefinition"/> as one row of the game's settings screen: label + control.
    /// All controls are added through <c>cfg.BxOut</c> to its current attach target (a panel on the mod settings page), so their names register in <c>BxOut</c>'s lookup table and <see cref="Sync"/> can find them with <c>Get(name)</c>.
    /// Panels are narrower than the game's category pages, so row widths are scaled down from the game's proportions to the panel's actual width; see <see cref="Widths"/>.
    /// </summary>
    internal static class SettingsRowRenderer
    {
        /// <summary>The game's label width; label and control share a row and align by this width.</summary>
        const float LabelWidth = 140f;

        /// <summary>
        /// Width of the game's setting row setter (value display area), in three sizes by form (see <see cref="Meter"/>) that must not be mixed: too wide and <c>addSliderCT</c> wraps the line, breaking the layout.
        /// </summary>
        const float SetterWidthCheckbox = 214f;
        const float SetterWidthChoices = 154f;
        const float SetterWidthNumeric = 114f;

        /// <summary>Width of the text input field, shrunk further to fit narrow panels.</summary>
        const float TextFieldWidth = 220f;

        /// <summary>Above this many options, switch from the checkbox form to the left/right arrow form (the game's "Window size" uses the latter).</summary>
        const int CheckboxMaxChoices = 2;

        /// <summary>Spacing between blocks in a row plus slack for the wrap check; addSliderCT wraps when it does not fit, so 2 pixels narrower is safer.</summary>
        const float RowSlack = 2f;

        /// <summary>When the game's label + meter + value area do not fit, everything shrinks, but not below this fraction of the game's size, or the text becomes unreadable.</summary>
        const float MinScale = 0.6f;

        /// <summary>Minimum meter width; in extremely narrow panels it is better to let addSliderCT wrap than to draw a negative width.</summary>
        const float MinMeterWidth = 24f;

        /// <summary>Widths of the label, meter and value area in a row. The meter + value area total is the same for all three forms (checkbox, choice, number), as in the game.</summary>
        readonly struct Widths
        {
            readonly float scale;
            readonly float meterPlusSetter;

            Widths(float label, float scale, float meterPlusSetter)
            {
                Label = label;
                this.scale = scale;
                this.meterPlusSetter = meterPlusSetter;
            }

            internal float Label { get; }

            /// <summary>Width left for controls after the label (gaps already subtracted); text fields do not exceed it either.</summary>
            internal float Controls => meterPlusSetter;

            internal (float Meter, float Setter) For(float vanillaSetter)
            {
                float setter = vanillaSetter * scale;
                return (Math.Max(MinMeterWidth, meterPlusSetter - setter), setter);
            }

            /// <summary>
            /// Sizes by <paramref name="available"/> (the full row width): if the game's row fits, uses the game's sizes (the <c>cfg.sliderw</c> family);
            /// otherwise shrinks the label and value area by the same ratio and the meter takes the rest.
            /// </summary>
            internal static Widths Of(UiCFG cfg, float available, float margin)
            {
                float vanillaMeterPlusSetter = cfg.sliderw + SetterWidthNumeric;
                float vanilla = LabelWidth + vanillaMeterPlusSetter + margin * 2f + RowSlack;
                float scale = vanilla <= 0f ? 1f : Math.Max(MinScale, Math.Min(1f, available / vanilla));
                float label = LabelWidth * scale;
                float rest = scale >= 1f
                    ? vanillaMeterPlusSetter
                    : Math.Max(0f, available - label - margin * 2f - RowSlack);
                return new Widths(label, scale, rest);
            }
        }

        /// <summary>
        /// Draws one setting's row: a label on the left and, on the right, the game control chosen by type (toggle, slider, choice, text field).
        /// Unknown setting types log a warning and are skipped.
        /// </summary>
        /// <param name="cfg">The game's settings screen.</param>
        /// <param name="box">The game panel to draw in; breaks the line first.</param>
        /// <param name="setting">The setting to draw.</param>
        /// <param name="row">The row's label and control are recorded here, and the whole row is struck through when search does not match; see <see cref="SettingsSearchFilter"/>.</param>
        internal static void Render(UiCFG cfg, UiBoxDesigner box, SettingDefinition setting,
                                    SettingsSearchFilter.RowRecorder row)
        {
            // Only after the line break is use_w the full row width (otherwise it is what remains of the current row).
            box.Br();
            float margin = box.CurrentAttachTarget.item_margin_x_px;
            Widths widths = Widths.Of(cfg, box.use_w, margin);

            FillBlock label = null;
            aBtn control = null;
            switch (setting)
            {
                case ToggleSetting s:
                    label = Label(box, s, widths);
                    control = Meter(cfg, box, s, widths, s.Value ? 1f : 0f, 0f, 1f, 1f,
                                    checkbox: true, keys: s.DisplayStateLabels,
                                    onChanged: cur => s.Value = cur >= 0.5f);
                    break;

                case SliderSetting s:
                    label = Label(box, s, widths);
                    control = Meter(cfg, box, s, widths, s.Value, s.Min, s.Max, s.Step,
                                    checkbox: false, keys: null,
                                    onChanged: cur => s.Value = cur);
                    break;

                case IntSetting s:
                    label = Label(box, s, widths);
                    control = Meter(cfg, box, s, widths, s.Value, s.Min, s.Max, s.Step,
                                    checkbox: false, keys: null,
                                    onChanged: cur => s.Value = (int)Math.Round(cur));
                    break;

                // Shared by ChoiceSetting and EnumSetting<T>: few options use a checkbox, many use the left/right arrow form.
                case IChoiceSetting c:
                    label = Label(box, setting, widths);
                    bool useCheckbox = c.Choices.Length <= CheckboxMaxChoices;
                    control = Meter(cfg, box, setting, widths, c.SelectedIndex, 0f, c.Choices.Length - 1, 1f,
                                    checkbox: useCheckbox, keys: c.DisplayChoices,
                                    onChanged: cur => c.SelectedIndex = (int)Math.Round(cur));
                    break;

                case TextSetting s:
                    label = Label(box, s, widths);
                    control = TextField(box, s, widths.Controls);
                    break;

                default:
                    Plugin.Logger.LogWarning($"[CradleLoader.Settings] Unrecognized setting type {setting.GetType().Name}; skipped.");
                    break;
            }

            row.View = SettingsSearchFilter.Strike(label, control);
        }

        /// <summary>All numeric rows end up on this one game meter control; they differ only in checkbox_mode and width.</summary>
        static aBtnMeterNel Meter(UiCFG cfg, UiBoxDesigner box, SettingDefinition s, Widths widths,
                                  float current, float min, float max, float step,
                                  bool checkbox, string[] keys, Action<float> onChanged)
        {
            // The three width sizes must be taken as pairs; see SetterWidthCheckbox.
            (float width, float setter) = widths.For(checkbox
                ? SetterWidthCheckbox
                : keys != null ? SetterWidthChoices : SetterWidthNumeric);

            return box.addSliderCT(new DsnDataSlider
            {
                name = s.RowKey,
                title = s.RowKey,
                skin_title = "",
                checkbox_mode = (byte)(checkbox ? 1 : 0),
                def = current,
                mn = min,
                mx = max,
                valintv = step,
                w = width,
                Adesc_keys = keys,
                fnChanged = (meter, _, cur) =>
                {
                    // Same as the game's fnChangeConfigValue: a locked row (for example struck through by search) takes no value.
                    if (meter.isLocked())
                    {
                        return false;
                    }

                    onChanged(cur);
                    return true;
                },
                fnHover = button => CLSettingsScreen.ShowDescription(cfg, button, s.DisplayDescription),
            }, setter);
        }

        static LabeledInputField TextField(UiBoxDesigner box, TextSetting s, float maxWidth)
        {
            // DsnDataInput has no fnHover field, so text rows do not pop up the description box on the right.
            return box.addInput(new DsnDataInput
            {
                name = s.RowKey,
                label = "",
                def = s.Value ?? "",
                w = maxWidth > 0f ? Math.Min(TextFieldWidth, maxWidth) : TextFieldWidth,
                max_len = s.MaxLength,
                fnChangedDelay = fld =>
                {
                    s.Value = fld.text;
                    return true;
                },
            });
        }

        /// <summary>Row label. The name follows the game's "P_Config_" + control name convention, so the game's <c>setMeterEnable</c> grays out the label too.</summary>
        static FillBlock Label(UiBoxDesigner box, SettingDefinition s, Widths widths)
        {
            return CLSettingsScreen.Caption(box, s.DisplayLabel, "P_Config_" + s.RowKey, widths.Label);
        }

        /// <summary>Pushes the setting's current value back to the control; uses <c>setValue</c> rather than <c>setValueAndCallFunc</c> because this syncs the display rather than being a player change.</summary>
        internal static void Sync(UiCFG cfg, SettingDefinition setting)
        {
            IVariableObject widget = cfg.BxOut.Get(setting.RowKey);

            switch (setting)
            {
                case ToggleSetting s when widget is aBtnMeter m:
                    m.setValue(s.Value ? 1f : 0f);
                    break;
                case IChoiceSetting c when widget is aBtnMeter m:
                    m.setValue(c.SelectedIndex);
                    break;
                case SliderSetting s when widget is aBtnMeter m:
                    m.setValue(s.Value);
                    break;
                case IntSetting s when widget is aBtnMeter m:
                    m.setValue(s.Value);
                    break;
                case TextSetting s when widget is LabeledInputField f:
                    f.setValue(s.Value ?? "", call_changed_delay: false);
                    break;
            }
        }
    }
}
