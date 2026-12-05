using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons
{
    public static class CLAddonsAPI
    {
        public static bool IsReady => AddonRuntime.IsReady;

        public static bool IsGameAdapterInstalled => AddonRuntime.IsGameAdapterInstalled;

        public static AddonCatalog Catalog => AddonRuntime.Catalog;

        public static IModifierSink Modifiers => AddonRuntime.Modifiers;

        public static IAddonStateStore State => AddonRuntime.State;

        /// <summary>需要已进入游戏（存档已载入）；否则返回 false。</summary>
        public static bool SetPluginEnabled(string pluginId, bool enabled) =>
            AddonRuntime.SetPluginEnabled(pluginId, enabled);

        /// <summary>需要已进入游戏（存档已载入）；否则返回 false。</summary>
        public static bool SetPluginObtained(string pluginId, bool obtained) =>
            AddonRuntime.SetPluginObtained(pluginId, obtained);

        /// <summary>需要已载入游戏（标题画面等没有玩家时）；否则返回 false。</summary>
        public static bool SetSkillEnabled(string skillId, bool enabled) =>
            AddonRuntime.SetSkillEnabled(skillId, enabled);

        /// <summary>需要已载入游戏（标题画面等没有玩家时）；否则返回 false。</summary>
        public static bool SetSkillObtained(string skillId, bool obtained) =>
            AddonRuntime.SetSkillObtained(skillId, obtained);

        /// <summary>技能开着且 Behavior 实现了 <see cref="ISkillTriggerBehavior"/> 时调用其 Trigger 并返回 true；效果同玩家按下触发键，但不看玩家能否操作。</summary>
        public static bool TriggerSkill(string skillId) => AddonRuntime.TriggerSkill(skillId);

        /// <summary>把扩展杖装到玩家身上。需要已进入游戏（有玩家）；id 不是杖或等级不在 0 到 4 时返回 false。</summary>
        public static bool EquipStaff(string itemId, int grade = 0) => AddonRuntime.EquipStaff(itemId, grade);
    }
}
