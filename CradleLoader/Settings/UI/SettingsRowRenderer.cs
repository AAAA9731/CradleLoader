using System;
using nel;
using XX;

namespace CradleLoader.Settings.UI
{
    /// <summary>
    /// 把一个 <see cref="SettingDefinition"/> 画成原版设置界面里的一行：标签 + 控件。
    /// 控件全部经 <c>cfg.BxOut</c> 加进它当前的挂载目标（模组设置页里的面板），这样名字注册进 <c>BxOut</c> 的检索表，<see cref="Sync"/> 能用 <c>Get(name)</c> 找回。
    /// 面板比原版分类页窄，一行的宽度按面板实际宽度从原版比例缩下来，见 <see cref="Widths"/>。
    /// </summary>
    internal static class SettingsRowRenderer
    {
        /// <summary>原版标签宽度；标签与控件同处一行，靠这个宽度对齐。</summary>
        const float LabelWidth = 140f;

        /// <summary>
        /// 原版设置行 setter（值显示区）宽度，按形态分三档（见 <see cref="Meter"/>），不能混用：超宽会被 <c>addSliderCT</c> 自动换行，排版就乱了。
        /// </summary>
        const float SetterWidthCheckbox = 214f;
        const float SetterWidthChoices = 154f;
        const float SetterWidthNumeric = 114f;

        /// <summary>文本输入框的宽度，面板窄时再缩到放得下。</summary>
        const float TextFieldWidth = 220f;

        /// <summary>超过这个选项数就从 checkbox 形态换成左右箭头形态（原版"窗口大小"就是后者）。</summary>
        const int CheckboxMaxChoices = 2;

        /// <summary>行内各块的间距与留给换行判断的余量；addSliderCT 放不下就自动换行，宁可窄 2 像素。</summary>
        const float RowSlack = 2f;

        /// <summary>原版标签 + 数值条 + 值显示区放不下时整体缩小，但不小于原版的这个比例，再小文字就认不出了。</summary>
        const float MinScale = 0.6f;

        /// <summary>数值条最窄不小于这个宽度，面板窄到极端时宁可让 addSliderCT 换行也不画出负宽度。</summary>
        const float MinMeterWidth = 24f;

        /// <summary>一行里标签、数值条、值显示区的宽度。三种形态（勾选、选项、数值）的数值条 + 值显示区总宽相同，原版如此。</summary>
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

            /// <summary>标签之后留给控件的宽度（已扣掉间距）；文本框也不超过它。</summary>
            internal float Controls => meterPlusSetter;

            internal (float Meter, float Setter) For(float vanillaSetter)
            {
                float setter = vanillaSetter * scale;
                return (Math.Max(MinMeterWidth, meterPlusSetter - setter), setter);
            }

            /// <summary>
            /// 按 <paramref name="available"/>（一整行的宽度）定宽：放得下原版那一行就照原版（<c>cfg.sliderw</c> 系列），
            /// 放不下就把标签和值显示区按同一比例缩小，数值条吃剩下的。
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
        /// 画一个设置项的一行：左边标签，右边按类型选的原版控件（开关、滑条、选项、文本框）。
        /// 不认识的设置项类型记一条警告后跳过。
        /// </summary>
        /// <param name="cfg">原版设置界面。</param>
        /// <param name="box">画在这个原版面板里，先换行再画。</param>
        /// <param name="setting">要画的设置项。</param>
        /// <param name="row">本行的标签和控件登记在这里，搜索不匹配时整行划去；见 <see cref="SettingsSearchFilter"/>。</param>
        internal static void Render(UiCFG cfg, UiBoxDesigner box, SettingDefinition setting,
                                    SettingsSearchFilter.RowRecorder row)
        {
            // 换行之后 use_w 才是整行的宽度（否则是当前行剩下的宽度）。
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

                // ChoiceSetting 与 EnumSetting<T> 共用：选项少用 checkbox，多用左右箭头形态。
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

        /// <summary>所有带数值的行最终都落到这一个原版 meter 控件上，区别只在 checkbox_mode 与宽度。</summary>
        static aBtnMeterNel Meter(UiCFG cfg, UiBoxDesigner box, SettingDefinition s, Widths widths,
                                  float current, float min, float max, float step,
                                  bool checkbox, string[] keys, Action<float> onChanged)
        {
            // 三档宽度须成对取，见 SetterWidthCheckbox。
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
                    // 与原版 fnChangeConfigValue 一样：锁定的行（例如被搜索划去）不收值。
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
            // DsnDataInput 无 fnHover 字段，文本行不会弹右侧说明框。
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

        /// <summary>行标签。名字沿用原版 "P_Config_" + 控件名 的约定，这样原版 <c>setMeterEnable</c> 能连标签一起置灰。</summary>
        static FillBlock Label(UiBoxDesigner box, SettingDefinition s, Widths widths)
        {
            return CLSettingsScreen.Caption(box, s.DisplayLabel, "P_Config_" + s.RowKey, widths.Label);
        }

        /// <summary>把设置项当前值推回控件显示；用 <c>setValue</c> 而非 <c>setValueAndCallFunc</c>，因这是同步显示不是玩家改值。</summary>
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
