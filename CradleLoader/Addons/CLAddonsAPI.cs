using CradleLoader.Addons.Adapters;
using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons
{
    /// <summary>Public entry point of Addons.</summary>
    public static class CLAddonsAPI
    {
        /// <summary>Whether the definition scan has finished.</summary>
        public static bool IsReady => AddonRuntime.IsReady;

        /// <summary>Whether the definitions have been installed into the game's item, plugin and skill tables.</summary>
        public static bool IsGameAdapterInstalled => AddonRuntime.IsGameAdapterInstalled;

        /// <summary>Catalog of all definitions.</summary>
        public static AddonCatalog Catalog => AddonRuntime.Catalog;

        /// <summary>Gets the game item key for a registered Addons item, plugin item or skill book. Returns null for an unknown ID. The key can be resolved before the game installs the item.</summary>
        public static string GetNativeItemKey(string addonId) =>
            string.IsNullOrEmpty(addonId) ? null : AliceItemCatalogAdapter.NativeKeyOfAddonId(Catalog, addonId);

        /// <summary>Registry of stat modifiers, shared by all mods.</summary>
        public static IModifierSink Modifiers => AddonRuntime.Modifiers;

        /// <summary>Obtained and on/off state of plugins and skills, read-only.</summary>
        public static IAddonStateStore State => AddonRuntime.State;

        /// <summary>Equips or unequips a custom plugin; returns true on success. Returns false if no game is in progress (no save loaded), the id is not a custom plugin, the plugin has not been obtained, or there are not enough slots.</summary>
        public static bool SetPluginEnabled(string pluginId, bool enabled) =>
            AddonRuntime.SetPluginEnabled(pluginId, enabled);

        /// <summary>Gives the player a custom plugin or takes it away; returns true on success. Returns false if no game is in progress (no save loaded) or the id is not a custom plugin.</summary>
        public static bool SetPluginObtained(string pluginId, bool obtained) =>
            AddonRuntime.SetPluginObtained(pluginId, obtained);

        /// <summary>Turns a learned custom skill on or off; returns true on success. Returns false if there is no player (title screen and so on), the id is not a custom skill, or the skill has not been learned.</summary>
        public static bool SetSkillEnabled(string skillId, bool enabled) =>
            AddonRuntime.SetSkillEnabled(skillId, enabled);

        /// <summary>Makes the player learn or forget a custom skill; returns true on success. Returns false if there is no player (title screen and so on) or the id is not a custom skill.</summary>
        public static bool SetSkillObtained(string skillId, bool obtained) =>
            AddonRuntime.SetSkillObtained(skillId, obtained);

        /// <summary>If the skill is on and its Behavior implements <see cref="ISkillTriggerBehavior"/>, calls its Trigger and returns true. Same effect as the player pressing the trigger keys, but ignores whether the player can act.</summary>
        public static bool TriggerSkill(string skillId) => AddonRuntime.TriggerSkill(skillId);

        /// <summary>Equips an extended staff on the player. Requires a game in progress (a player exists); returns false if the id is not a staff or the grade is not 0 to 4.</summary>
        public static bool EquipStaff(string itemId, int grade = 0) => AddonRuntime.EquipStaff(itemId, grade);
    }
}
