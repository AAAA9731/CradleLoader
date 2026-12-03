using System;
using BepInEx.Configuration;
using CradleLoader.Localization;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 一个设置项的 UI 无关描述，渲染层和存储层都只认这个模型。模组不直接接触它：设置项由静态字段加特性声明，值就在字段里。
    /// <see cref="Label"/>/<see cref="Description"/> 存的是原始串，遵守 <see cref="LocalizedString"/> 的 <c>&amp;</c> 约定；求值推迟到 <c>Display*</c> 属性，因注册发生在 <c>Plugin.Start</c>，此时语言表未必已建好。
    /// </summary>
    internal abstract class SettingDefinition
    {
        /// <summary>组内唯一，直接作为配置文件里的键。一旦发布就别再改：改了等于把用户的设置重置。</summary>
        public string Id { get; }

        /// <summary>界面上的行标签（原始串，可能是 <c>&amp;</c> 开头的本地化键）。</summary>
        public string Label { get; }

        /// <summary>悬停说明框文字（原始串，可能是本地化键）；为 null/空串则说明框收起。</summary>
        public string Description { get; internal set; }

        /// <summary>按当前语言求值之后的行标签。</summary>
        public string DisplayLabel => CLAPI.Localization.Text(Label);

        /// <summary>按当前语言求值之后的说明文字；<see cref="Description"/> 为 null 时同样是 null。</summary>
        public string DisplayDescription => CLAPI.Localization.Text(Description);

        /// <summary>由 <see cref="SettingGroup.Add"/> 回填。</summary>
        internal SettingGroup Group { get; set; }

        private protected SettingDefinition(string id, string label)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("Setting Id cannot be empty", nameof(id));
            }

            Id = id;
            Label = string.IsNullOrEmpty(label) ? id : label;
        }

        /// <summary>控件注册名/<c>DsnData.title</c>；须带前缀以免撞上原版按 <c>aBtn.title</c> 做 switch 的分支。</summary>
        internal string RowKey => "plrs:" + Group?.ModId + ":" + Id;
    }

    /// <summary>
    /// 带值、需要持久化的设置项。非泛型层供存储/渲染以 <see cref="object"/> 统一处理。
    /// 值的真身是模组的静态字段：读值现读字段，改值直接写字段。配置文件只在两个时刻和字段同步：
    /// 启动时把文件里的值灌进字段（<see cref="LoadFromConfig"/>），提交时把字段写回文件（<see cref="SaveToConfig"/>）。
    /// </summary>
    internal abstract class ValueSettingDefinition : SettingDefinition
    {
        private protected ValueSettingDefinition(string id, string label, object defaultValue)
            : base(id, label)
        {
            DefaultValue = defaultValue;
        }

        public object DefaultValue { get; }

        public abstract Type ValueType { get; }

        /// <summary>读模组的静态字段，由 <see cref="SettingsAttributeScanner"/> 挂上；值按本设置项的存储类型给出（<c>double</c> 字段给 <c>float</c>）。</summary>
        internal Func<object> ReadField;

        /// <summary>写模组的静态字段，由 <see cref="SettingsAttributeScanner"/> 挂上。</summary>
        internal Action<object> WriteField;

        /// <summary>该项在配置文件里的条目，由 <see cref="SettingsStore"/> 绑定；绑定失败时为 null，该项不落盘。</summary>
        internal ConfigEntryBase Entry;

        /// <summary>值变化时触发（拖动滑块的每一步都会触发，与原版"改动即时生效"一致）。</summary>
        public event Action<object> Changed;

        /// <summary>当前值：现读字段，并夹进合法范围（只影响读出的值，不回写字段）。写入等同玩家改值。</summary>
        public object BoxedValue
        {
            get => Coerce(ReadField());
            set => Apply(value, notify: true);
        }

        /// <summary>启动时调用：配置文件里的值灌进字段，不触发 <see cref="Changed"/>（加载不是玩家改值）。</summary>
        internal void LoadFromConfig()
        {
            if (Entry != null)
            {
                Apply(Entry.BoxedValue, notify: false);
            }
        }

        /// <summary>提交时调用：字段的当前值写回配置条目，落盘由 <see cref="SettingsStore.Commit"/> 统一做。</summary>
        internal void SaveToConfig()
        {
            if (Entry != null)
            {
                Entry.BoxedValue = BoxedValue;
            }
        }

        /// <summary>
        /// 写字段：先经 <see cref="Coerce"/> 夹到合法范围（手改 .cfg 可能写进越界值）。
        /// <paramref name="notify"/> 为 false 时不触发 <see cref="Changed"/>（加载时用）。
        /// </summary>
        internal void Apply(object value, bool notify)
        {
            value = Coerce(value);

            try
            {
                WriteField(value);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[CradleLoader.Settings] Failed to write the field of {RowKey}: {e}");
                return;
            }

            if (!notify)
            {
                return;
            }

            try
            {
                Changed?.Invoke(value);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[CradleLoader.Settings] A Changed subscriber of {RowKey} threw an exception: {e}");
            }
        }

        /// <summary>写入前把值夹进合法范围；默认原样返回。非法配置（如 Min &gt; Max）或类型不对的值也原样返回，不抛。</summary>
        private protected virtual object Coerce(object value) => value;

        /// <summary>由 <see cref="SettingsStore"/> 调用；子类用自己的具体类型走 <c>ConfigFile.Bind&lt;T&gt;</c>。</summary>
        internal abstract ConfigEntryBase BindTo(ConfigFile file, string section);
    }

    /// <summary>带值设置项的强类型层，给模组作者用。</summary>
    internal abstract class ValueSettingDefinition<T> : ValueSettingDefinition
    {
        private protected ValueSettingDefinition(string id, string label, T defaultValue)
            : base(id, label, defaultValue) { }

        public override Type ValueType => typeof(T);

        public T Value
        {
            get => BoxedValue is T typed ? typed : (T)DefaultValue;
            set => BoxedValue = value;
        }

        internal override ConfigEntryBase BindTo(ConfigFile file, string section)
            => file.Bind(section, Id, (T)DefaultValue, ConfigComment);

        /// <summary>
        /// 写进 .cfg 的注释；多行保留。BepInEx 6 写配置时会对说明里的每个换行补一个 <c>## </c>，逐行都成为注释。
        /// 这里只把换行统一成 <c>\n</c>：BepInEx 只认 <c>\n</c>，而读取端 <c>File.ReadAllLines</c> 也把单独的 <c>\r</c> 当换行，
        /// 不统一的话续行会丢掉 <c>## </c> 前缀，变成不合法的配置行。
        /// </summary>
        string ConfigComment
        {
            get
            {
                // 用求值后的文案，手改 .cfg 的玩家应看到"严格模式"而非键名。
                string text = string.IsNullOrEmpty(Description) ? DisplayLabel : DisplayDescription;
                return text.Replace("\r\n", "\n").Replace('\r', '\n');
            }
        }
    }

    /// <summary>开关。渲染成原版的 checkbox 型 meter（<c>checkbox_mode = 1</c> + 两个 desc key）。</summary>
    internal sealed class ToggleSetting : ValueSettingDefinition<bool>
    {
        internal ToggleSetting(string id, string label, bool def) : base(id, label, def) { }

        /// <summary>关/开两态的显示文案（原始串），缺省 "OFF"/"ON"。</summary>
        public string[] StateLabels { get; internal set; } = ["OFF", "ON"];

        /// <summary>按当前语言求值之后的两态文案。</summary>
        public string[] DisplayStateLabels => CLAPI.Localization.TextAll(StateLabels);
    }

    /// <summary>浮点滑条。原版音量条就是这个形态（只是它用 0..100 的整数刻度）。</summary>
    internal sealed class SliderSetting : ValueSettingDefinition<float>
    {
        internal SliderSetting(string id, string label, float def) : base(id, label, def) { }

        public float Min { get; internal set; }
        public float Max { get; internal set; } = 1f;
        public float Step { get; internal set; } = 0.1f;

        private protected override object Coerce(object value)
        {
            // Min > Max 是非法配置，原样返回，不让夹取出错。
            if (value is float f && Min <= Max)
            {
                // NaN 夹不掉（比较全为假），手改 .cfg 写出 NaN 时退回默认值。
                if (float.IsNaN(f))
                {
                    return DefaultValue;
                }

                return Math.Min(Math.Max(f, Min), Max);
            }

            return value;
        }
    }

    /// <summary>整数滑条，与 <see cref="SliderSetting"/> 走同一个 meter 控件，<c>valintv</c> 固定为步长。</summary>
    internal sealed class IntSetting : ValueSettingDefinition<int>
    {
        internal IntSetting(string id, string label, int def) : base(id, label, def) { }

        public int Min { get; internal set; }
        public int Max { get; internal set; } = 100;
        public int Step { get; internal set; } = 1;

        private protected override object Coerce(object value)
        {
            if (value is int i && Min <= Max)
            {
                return Math.Min(Math.Max(i, Min), Max);
            }

            return value;
        }
    }

    /// <summary>多选一设置项的非泛型视角，让渲染层只按"选项文案 + 当前下标"操作，与具体值类型（下标或枚举）无关。</summary>
    internal interface IChoiceSetting
    {
        string[] Choices { get; }

        /// <summary>按当前语言求值之后的选项文案，长度与 <see cref="Choices"/> 一致。</summary>
        string[] DisplayChoices { get; }

        /// <summary>越界的下标一律忽略，调用方不必自己夹取值范围。</summary>
        int SelectedIndex { get; set; }
    }

    /// <summary>多选一，值是选项下标。渲染成原版的左右箭头选择器（<c>Adesc_keys</c> + CtSetterMeter）。</summary>
    internal sealed class ChoiceSetting : ValueSettingDefinition<int>, IChoiceSetting
    {
        internal ChoiceSetting(string id, string label, string[] choices, int def)
            : base(id, label, def)
        {
            Choices = choices;
        }

        public string[] Choices { get; }

        private protected override object Coerce(object value)
        {
            if (value is int index && Choices is { Length: > 0 })
            {
                return Math.Min(Math.Max(index, 0), Choices.Length - 1);
            }

            return value;
        }

        string[] IChoiceSetting.DisplayChoices => CLAPI.Localization.TextAll(Choices);

        int IChoiceSetting.SelectedIndex
        {
            get => Value;
            set
            {
                if (value >= 0 && value < Choices.Length)
                {
                    Value = value;
                }
            }
        }
    }

    /// <summary>枚举，值就是枚举本身（配置文件里存枚举名，比存下标更抗改动）。</summary>
    internal sealed class EnumSetting<TEnum> : ValueSettingDefinition<TEnum>, IChoiceSetting
        where TEnum : struct, Enum
    {
        /// <summary>选项文案由调用方（扫描器）核对过长度，为 null 时用枚举名。</summary>
        internal EnumSetting(string id, string label, TEnum def, string[] choices) : base(id, label, def)
        {
            Values = (TEnum[])Enum.GetValues(typeof(TEnum));
            Choices = choices ?? Enum.GetNames(typeof(TEnum));
        }

        public TEnum[] Values { get; }

        /// <summary>选项显示文案（原始串），缺省是枚举名。</summary>
        public string[] Choices { get; }

        string[] IChoiceSetting.DisplayChoices => CLAPI.Localization.TextAll(Choices);

        int IChoiceSetting.SelectedIndex
        {
            // 手改配置为已删除的枚举名时 IndexOf 给 -1，退回第一项而非空白界面。
            get => Math.Max(0, Array.IndexOf(Values, Value));
            set
            {
                if (value >= 0 && value < Values.Length)
                {
                    Value = Values[value];
                }
            }
        }
    }

    /// <summary>文本输入。</summary>
    internal sealed class TextSetting : ValueSettingDefinition<string>
    {
        internal TextSetting(string id, string label, string def) : base(id, label, def ?? "") { }

        public int MaxLength { get; internal set; } = -1;
        public float Width { get; internal set; } = 220f;

        private protected override object Coerce(object value)
        {
            // 字段为 null 时按空串处理，配置文件与输入框都不收 null。
            if (value == null)
            {
                return "";
            }

            // MaxLength < 0 表示不限长。
            if (value is string text && MaxLength >= 0 && text.Length > MaxLength)
            {
                return text.Substring(0, MaxLength);
            }

            return value;
        }
    }
}
