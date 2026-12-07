using System;
using System.Collections.Generic;
using System.IO;

namespace CradleLoader.Settings
{
    /// <summary>
    /// A mod's set of settings. <see cref="ModId"/> is also the config file name,
    /// and <see cref="DisplayName"/> is the section title rendered in the game's settings screen.
    /// </summary>
    internal sealed class SettingGroup
    {
        readonly List<SettingDefinition> settings = [];
        readonly Dictionary<string, SettingDefinition> byId = new(StringComparer.Ordinal);

        internal SettingGroup(string modId, string displayName)
        {
            if (string.IsNullOrEmpty(modId))
            {
                throw new ArgumentException("ModId cannot be empty", nameof(modId));
            }

            // ModId becomes part of a file path, so invalid characters must be rejected up front.
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                if (modId.IndexOf(c) >= 0)
                {
                    throw new ArgumentException($"ModId contains the illegal file name character '{c}': {modId}", nameof(modId));
                }
            }

            ModId = modId;
            DisplayName = string.IsNullOrEmpty(displayName) ? modId : displayName;
        }

        public string ModId { get; }

        /// <summary>Raw section title, possibly a localization key starting with <c>&amp;&amp;</c>.</summary>
        public string DisplayName { get; internal set; }

        /// <summary>The section title evaluated for the current language; deferred until here for the same reason as the <c>Display*</c> properties of <see cref="SettingDefinition"/>.</summary>
        public string DisplayTitle => CLAPI.Localization.Text(DisplayName);

        /// <summary>Sort weight between sections, smaller first; ties keep registration order.</summary>
        public int Order { get; internal set; }

        /// <summary>Assembly of the first class declaring this section (never null); the mod settings page uses it to file the section under a mod.</summary>
        internal System.Reflection.Assembly OwnerAssembly { get; set; }

        /// <summary>Whether this is CradleLoader's own section rather than a third-party mod's. The reset prompt uses it to tell "loader settings" from "mod settings".</summary>
        internal bool IsLoaderGroup => OwnerAssembly == typeof(Plugin).Assembly;

        public IReadOnlyList<SettingDefinition> Settings => settings;

        internal void Add(SettingDefinition setting)
        {
            if (byId.ContainsKey(setting.Id))
            {
                throw new ArgumentException($"Group {ModId} already has a setting with Id {setting.Id}");
            }

            setting.Group = this;
            settings.Add(setting);
            byId[setting.Id] = setting;
        }
    }
}
