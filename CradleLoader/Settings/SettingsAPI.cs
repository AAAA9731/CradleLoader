using System;
using System.Collections.Generic;
using System.Linq;

namespace CradleLoader.Settings
{
    /// <summary>
    /// Settings API, from <see cref="CLAPI.Settings"/>. Settings are declared with <see cref="CLSettingAttribute"/> on static fields (and <see cref="CLSettingGroupAttribute"/> on the class),
    /// scanned and registered during <c>Plugin.Start</c>, shown in the game's settings screen, and stored in <c>BepInEx/config/CradleLoader/&lt;modId&gt;.cfg</c>.
    /// The field is the value: at startup it is read from the config file; it is written back when the player confirms the settings screen (or <see cref="Save"/> is called); when the player cancels, fields return to their values from when the settings screen opened.
    /// </summary>
    public class SettingsAPI
    {
        internal SettingsAPI() { }

        readonly List<SettingGroup> groups = [];
        readonly Dictionary<string, SettingGroup> byModId = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Snapshot of <see cref="groups"/> sorted by <see cref="SettingGroup.Order"/>; null means it needs re-sorting and is cleared when a new group is registered.</summary>
        IReadOnlyList<SettingGroup> sortedGroups;

        /// <summary>
        /// Called by <see cref="SettingsAttributeScanner"/>: gets a mod's settings group (reusing an existing one for the same <paramref name="modId"/>, otherwise creating it)
        /// and hands it to <paramref name="populate"/> to add settings; if any were added, registers the group, binds storage right away and loads the saved values into the fields.
        /// Returns the number of settings <paramref name="populate"/> added; with 0, a newly created group is not registered.
        /// </summary>
        /// <param name="modId">Mod identifier, used directly as the config file name; must not contain invalid file name characters</param>
        /// <param name="displayName">Section title; defaults to <paramref name="modId"/></param>
        /// <param name="order">Section sort weight, smaller first</param>
        /// <param name="owner">Assembly of the class declaring the section, used to tell the loader's own sections from third-party mods'</param>
        /// <param name="populate">Callback that adds settings to the group; returns how many it added</param>
        internal int Declare(string modId, string displayName, int order, System.Reflection.Assembly owner, Func<SettingGroup, int> populate)
        {
            bool known = byModId.TryGetValue(modId, out SettingGroup group);
            if (!known)
            {
                group = new SettingGroup(modId, displayName)
                {
                    Order = order,
                    OwnerAssembly = owner,
                };
            }
            else if (!string.IsNullOrEmpty(displayName))
            {
                // order and owner are not overwritten: a later class's default weight 0 must not upset the order set by the first declarer, and the section stays with the first declaring assembly.
                group.DisplayName = displayName;
            }

            int added = populate(group);
            if (added == 0)
            {
                return 0;
            }

            if (!known)
            {
                byModId[modId] = group;
                groups.Add(group);
                sortedGroups = null;
            }

            SettingsStore.Bind(group);
            return added;
        }

        /// <summary>Sections sorted by registration order + <see cref="SettingGroup.Order"/>; cached and re-sorted only after a new group is registered.</summary>
        internal IReadOnlyList<SettingGroup> Groups
            => sortedGroups ??= groups.OrderBy(g => g.Order).ToList();

        internal IEnumerable<SettingDefinition> AllSettings
            => groups.SelectMany(g => g.Settings);

        /// <summary>
        /// Writes the current values of all mod settings fields to the config files. Called automatically when the player confirms the settings screen;
        /// call it when a mod changed a settings field in code and wants to save right away (rather than waiting for the player to confirm settings next time).
        /// Calling it while the settings screen is open does not affect "Cancel": cancelling still restores the values from when the screen opened, and the config file is reverted too.
        /// </summary>
        public void Save() => SettingsStore.Commit(retakeSnapshot: false);
    }
}
