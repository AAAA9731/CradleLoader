using System;

namespace CradleLoader.Settings
{
    /// <summary>
    /// Put on a static field to make it a setting; the field itself holds the value. Use together with <see cref="CLSettingGroupAttribute"/> on the class.
    /// Code reads and writes the field directly, and the settings screen shows its current value; to save right after a change call <c>CLAPI.Settings.Save()</c>, otherwise it is saved the next time the player confirms the settings screen.
    /// The control type is inferred from the field type (<c>bool</c>→toggle, <c>float</c>/<c>double</c>→slider, <c>int</c>→integer slider or single choice, <c>enum</c>→selector, <c>string</c>→text input).
    /// <see cref="Label"/>/<see cref="Description"/>/<see cref="Choices"/> follow the <c>&amp;&amp;key</c> localization key convention (see <see cref="Localization.LocalizedString"/>),
    /// with translations in the mod's <c>.clang</c>; keys use only letters, digits and underscores and carry the mod name as a prefix.
    /// </summary>
    /// <example>
    /// <code>
    /// [CLSettingGroup("mymod", "&amp;&amp;mymod_settings_group", OnLoaded = nameof(Apply))]
    /// static class MyConfig
    /// {
    ///     [CLSetting("&amp;&amp;mymod_settings_show_hud", Description = "&amp;&amp;mymod_settings_show_hud_desc",
    ///         OnChanged = nameof(Apply))]
    ///     public static bool ShowHud = true;
    ///
    ///     // Literal text is fine when not planning multiple languages
    ///     [CLSetting("Opacity", Min = 0, Max = 1, Step = 0.05)]
    ///     public static float Opacity = 0.8f;
    ///
    ///     // Reached after startup loading and after every change by the player
    ///     static void Apply() => MyHud.SetVisible(ShowHud);
    /// }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public sealed class CLSettingAttribute : Attribute
    {
        /// <summary>Declares the field as a setting; <paramref name="label"/> is the name shown in the UI.</summary>
        public CLSettingAttribute(string label) => Label = label;

        /// <summary>Name shown in the UI; text starting with <c>&amp;&amp;</c> is a localization key.</summary>
        public string Label { get; }

        /// <summary>Key used for persistence; defaults to the field name. Do not change it after release: changing it resets players' settings.</summary>
        public string Id { get; set; }

        /// <summary>Text of the description box on the right on hover; text starting with <c>&amp;&amp;</c> is a localization key.</summary>
        public string Description { get; set; }

        /// <summary>Comment written above this entry in the config file (<c>BepInEx/config/CradleLoader/&lt;modId&gt;.cfg</c>), written as is, not localized; no comment when empty.</summary>
        public string Comment { get; set; }

        /// <summary>Lower bound for numbers; default 0.</summary>
        public double Min { get; set; }

        /// <summary>Upper bound for numbers; default 1 for floating point, 100 for integers.</summary>
        public double Max { get; set; } = double.NaN;

        /// <summary>Step for numbers; default 0.1 for floating point, 1 for integers.</summary>
        public double Step { get; set; } = double.NaN;

        /// <summary>Option texts. An <c>int</c> field becomes a single choice (value = index); an <c>enum</c> field replaces the enum names (length must equal the member count); a <c>bool</c> field uses them as the off/on texts.</summary>
        public string[] Choices { get; set; }

        /// <summary>Maximum length for text; -1 for unlimited.</summary>
        public int MaxLength { get; set; } = -1;

        /// <summary>Sort weight within the group, smaller first; ties keep the field declaration order in the class.</summary>
        public int Order { get; set; }

        /// <summary>
        /// Name of a static method called after the value changes (looked up in the same class; signature <c>static void M()</c> or <c>static void M(T value)</c>).
        /// Fires on every step of a player change and on cancel rollback, but not when the config is loaded at startup; use <see cref="CLSettingGroupAttribute.OnLoaded"/> for that.
        /// </summary>
        public string OnChanged { get; set; }
    }

    /// <summary>
    /// Put on a static class to declare which mod section all <see cref="CLSettingAttribute"/> fields in it belong to.
    /// <see cref="SettingsAttributeScanner"/> scans and registers them automatically during <c>Plugin.Start</c>.
    /// The "Mod Settings" button at the bottom of the settings screen's first page opens the mod settings page: mods listed on the left, all sections of the selected mod on the right; a section belongs to a mod by the assembly of the class that declares it.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class CLSettingGroupAttribute : Attribute
    {
        /// <summary>Declares which mod section this class's settings belong to; several classes with the same <paramref name="modId"/> merge into one section.</summary>
        public CLSettingGroupAttribute(string modId, string displayName = null)
        {
            ModId = modId;
            DisplayName = displayName;
        }

        /// <summary>Mod identifier, used directly as the config file name.</summary>
        public string ModId { get; }

        /// <summary>Section title; text starting with <c>&amp;&amp;</c> is a localization key; defaults to <see cref="ModId"/>.</summary>
        public string DisplayName { get; }

        /// <summary>Section sort weight, smaller first.</summary>
        public int Order { get; set; }

        /// <summary>
        /// Name of a static method called after all values of the group are loaded from the config file (signature <c>static void M()</c>); called during <c>Plugin.Start</c>, when all fields hold their values from the last exit and can safely be applied to runtime state.
        /// </summary>
        public string OnLoaded { get; set; }
    }
}
