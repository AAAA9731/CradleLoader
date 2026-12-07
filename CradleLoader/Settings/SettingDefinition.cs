using System;
using BepInEx.Configuration;
using CradleLoader.Localization;

namespace CradleLoader.Settings
{
    /// <summary>
    /// UI-independent description of a setting; both the rendering and storage layers work only with this model. Mods never touch it directly: settings are declared by static fields with attributes, and the value lives in the field.
    /// <see cref="Label"/>/<see cref="Description"/> hold the raw strings following the <c>&amp;&amp;key</c> convention of <see cref="LocalizedString"/>; evaluation is deferred to the <c>Display*</c> properties because registration happens in <c>Plugin.Start</c>, when the language table may not be built yet.
    /// The real value is the mod's static field: reading reads the field and writing writes it. The config file syncs with the field only at two moments:
    /// at startup the file's value is loaded into the field (<see cref="LoadFromConfig"/>), and on submit the field is written back to the file (<see cref="SaveToConfig"/>).
    /// </summary>
    internal abstract class SettingDefinition
    {
        /// <summary>Unique within the group and used directly as the config file key. Do not change it after release: changing it resets the user's setting.</summary>
        public string Id { get; }

        /// <summary>Row label in the UI (raw string, possibly a localization key starting with <c>&amp;&amp;</c>).</summary>
        public string Label { get; }

        /// <summary>Hover description text (raw string, possibly a localization key); null/empty hides the description box.</summary>
        public string Description { get; internal set; }

        /// <summary>Comment for this entry in the config file, from the attribute's <see cref="CLSettingAttribute.Comment"/>, written as is; null means no comment.</summary>
        public string Comment { get; internal set; }

        /// <summary>The row label evaluated for the current language.</summary>
        public string DisplayLabel => CLAPI.Localization.Text(Label);

        /// <summary>The description evaluated for the current language; null when <see cref="Description"/> is null.</summary>
        public string DisplayDescription => CLAPI.Localization.Text(Description);

        /// <summary>Set by <see cref="SettingGroup.Add"/>.</summary>
        internal SettingGroup Group { get; set; }

        private protected SettingDefinition(string id, string label, object defaultValue)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("Setting Id cannot be empty", nameof(id));
            }

            Id = id;
            Label = string.IsNullOrEmpty(label) ? id : label;
            DefaultValue = defaultValue;
        }

        /// <summary>Control registration name/<c>DsnData.title</c>; prefixed so it never matches the game's switch branches on <c>aBtn.title</c>.</summary>
        internal string RowKey => "plrs:" + Group?.ModId + ":" + Id;

        public object DefaultValue { get; }

        /// <summary>Reads the mod's static field; attached by <see cref="SettingsAttributeScanner"/>. The value comes in this setting's storage type (a <c>double</c> field gives <c>float</c>).</summary>
        internal Func<object> ReadField;

        /// <summary>Writes the mod's static field; attached by <see cref="SettingsAttributeScanner"/>.</summary>
        internal Action<object> WriteField;

        /// <summary>This setting's entry in the config file, bound by <see cref="SettingsStore"/>; null if binding failed, in which case it is not saved.</summary>
        internal ConfigEntryBase Entry;

        /// <summary>Raised when the value changes (on every step of dragging a slider, matching the game's "changes apply immediately").</summary>
        public event Action<object> Changed;

        /// <summary>Current value: reads the field and clamps it to the valid range (only the returned value; the field is not written back). Setting it is the same as the player changing the value.</summary>
        public object BoxedValue
        {
            get => Coerce(ReadField());
            set => Apply(value, notify: true);
        }

        /// <summary>Called at startup: loads the config file's value into the field without raising <see cref="Changed"/> (loading is not a player change).</summary>
        internal void LoadFromConfig()
        {
            if (Entry != null)
            {
                Apply(Entry.BoxedValue, notify: false);
            }
        }

        /// <summary>Called on submit: writes the field's current value back to the config entry; <see cref="SettingsStore.Commit"/> does the saving.</summary>
        internal void SaveToConfig()
        {
            if (Entry != null)
            {
                Entry.BoxedValue = BoxedValue;
            }
        }

        /// <summary>
        /// Writes the field: first clamps to the valid range through <see cref="Coerce"/> (a hand-edited .cfg may contain out-of-range values).
        /// When <paramref name="notify"/> is false, <see cref="Changed"/> is not raised (used when loading).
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

        /// <summary>Clamps the value to the valid range before writing; returns it unchanged by default. Invalid configuration (such as Min &gt; Max) or a value of the wrong type is also returned unchanged, without throwing.</summary>
        private protected virtual object Coerce(object value) => value;

        /// <summary>Called by <see cref="SettingsStore"/>; subclasses go through <c>ConfigFile.Bind&lt;T&gt;</c> with their concrete type.</summary>
        internal abstract ConfigEntryBase BindTo(ConfigFile file, string section);
    }

    /// <summary>Strongly typed layer of a setting: binds the config entry by value type.</summary>
    internal abstract class SettingDefinition<T> : SettingDefinition
    {
        private protected SettingDefinition(string id, string label, T defaultValue)
            : base(id, label, defaultValue) { }

        public T Value
        {
            get => BoxedValue is T typed ? typed : (T)DefaultValue;
            set => BoxedValue = value;
        }

        internal override ConfigEntryBase BindTo(ConfigFile file, string section)
            => file.Bind(section, Id, (T)DefaultValue, ConfigComment);

        /// <summary>
        /// The comment written to the .cfg is the <see cref="SettingDefinition.Comment"/> text, multiline preserved. When writing config, BepInEx 6 adds a <c>## </c> after every newline in the description, so every line becomes a comment.
        /// Here newlines are only normalized to <c>\n</c>: BepInEx only recognizes <c>\n</c>, while the reader <c>File.ReadAllLines</c> also treats a lone <c>\r</c> as a newline,
        /// so without normalizing, continuation lines lose the <c>## </c> prefix and become invalid config lines.
        /// </summary>
        string ConfigComment => (Comment ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
    }

    /// <summary>Toggle. Rendered as the game's checkbox-style meter (<c>checkbox_mode = 1</c> + two desc keys).</summary>
    internal sealed class ToggleSetting : SettingDefinition<bool>
    {
        internal ToggleSetting(string id, string label, bool def) : base(id, label, def) { }

        /// <summary>Display texts for the off/on states (raw strings); default "OFF"/"ON".</summary>
        public string[] StateLabels { get; internal set; } = ["OFF", "ON"];

        /// <summary>The two state texts evaluated for the current language.</summary>
        public string[] DisplayStateLabels => CLAPI.Localization.TextAll(StateLabels);
    }

    /// <summary>Floating-point slider. The game's volume bars have this form (though they use an integer 0..100 scale).</summary>
    internal sealed class SliderSetting : SettingDefinition<float>
    {
        internal SliderSetting(string id, string label, float def) : base(id, label, def) { }

        public float Min { get; internal set; }
        public float Max { get; internal set; } = 1f;
        public float Step { get; internal set; } = 0.1f;

        private protected override object Coerce(object value)
        {
            // Min > Max is invalid configuration; return the value unchanged so clamping does not misbehave.
            if (value is float f && Min <= Max)
            {
                // NaN cannot be clamped (all comparisons are false); fall back to the default when a hand-edited .cfg contains NaN.
                if (float.IsNaN(f))
                {
                    return DefaultValue;
                }

                return Math.Min(Math.Max(f, Min), Max);
            }

            return value;
        }
    }

    /// <summary>Integer slider, using the same meter control as <see cref="SliderSetting"/>, with <c>valintv</c> fixed to the step.</summary>
    internal sealed class IntSetting : SettingDefinition<int>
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

    /// <summary>Non-generic view of a single-choice setting, so the rendering layer only deals with "option texts + current index", independent of the value type (index or enum).</summary>
    internal interface IChoiceSetting
    {
        string[] Choices { get; }

        /// <summary>Option texts evaluated for the current language, same length as <see cref="Choices"/>.</summary>
        string[] DisplayChoices { get; }

        /// <summary>Out-of-range indexes are ignored, so callers need not clamp.</summary>
        int SelectedIndex { get; set; }
    }

    /// <summary>Single choice whose value is the option index. Rendered as the game's left/right arrow selector (<c>Adesc_keys</c> + CtSetterMeter).</summary>
    internal sealed class ChoiceSetting : SettingDefinition<int>, IChoiceSetting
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

    /// <summary>Enum whose value is the enum itself (the config file stores the enum name, which survives changes better than an index).</summary>
    internal sealed class EnumSetting<TEnum> : SettingDefinition<TEnum>, IChoiceSetting
        where TEnum : struct, Enum
    {
        /// <summary>The caller (the scanner) has checked the option texts' length; null uses the enum names.</summary>
        internal EnumSetting(string id, string label, TEnum def, string[] choices) : base(id, label, def)
        {
            Values = (TEnum[])Enum.GetValues(typeof(TEnum));
            Choices = choices ?? Enum.GetNames(typeof(TEnum));
        }

        public TEnum[] Values { get; }

        /// <summary>Option display texts (raw strings); the enum names by default.</summary>
        public string[] Choices { get; }

        string[] IChoiceSetting.DisplayChoices => CLAPI.Localization.TextAll(Choices);

        int IChoiceSetting.SelectedIndex
        {
            // When a hand-edited config names a removed enum member, IndexOf gives -1; fall back to the first option rather than a blank UI.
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

    /// <summary>Text input.</summary>
    internal sealed class TextSetting : SettingDefinition<string>
    {
        internal TextSetting(string id, string label, string def) : base(id, label, def ?? "") { }

        public int MaxLength { get; internal set; } = -1;

        private protected override object Coerce(object value)
        {
            // A null field is treated as an empty string; neither the config file nor the input field accepts null.
            if (value == null)
            {
                return "";
            }

            // MaxLength < 0 means unlimited length.
            if (value is string text && MaxLength >= 0 && text.Length > MaxLength)
            {
                return text.Substring(0, MaxLength);
            }

            return value;
        }
    }
}
