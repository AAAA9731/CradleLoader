using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons
{
    /// <summary>Addons 的公开入口。</summary>
    public static class CLAddonsAPI
    {
        /// <summary>定义扫描是否已经完成。</summary>
        public static bool IsReady => AddonRuntime.IsReady;

        /// <summary>定义是否已经装进原版的物品表、插件表和技能表。</summary>
        public static bool IsGameAdapterInstalled => AddonRuntime.IsGameAdapterInstalled;

        /// <summary>全部定义的目录。</summary>
        public static AddonCatalog Catalog => AddonRuntime.Catalog;

        /// <summary>数值修正的登记表，各模组共用。</summary>
        public static IModifierSink Modifiers => AddonRuntime.Modifiers;

        /// <summary>插件和技能的获得、开关状态，只读查询。</summary>
        public static IAddonStateStore State => AddonRuntime.State;

        /// <summary>装上或卸下一个自定义插件，成功返回 true。没进入游戏（存档没载入）、id 不是自定义插件、还没得到这个插件，或插槽不够装不上时返回 false。</summary>
        public static bool SetPluginEnabled(string pluginId, bool enabled) =>
            AddonRuntime.SetPluginEnabled(pluginId, enabled);

        /// <summary>给玩家或拿走一个自定义插件，成功返回 true。没进入游戏（存档没载入）或 id 不是自定义插件时返回 false。</summary>
        public static bool SetPluginObtained(string pluginId, bool obtained) =>
            AddonRuntime.SetPluginObtained(pluginId, obtained);

        /// <summary>开启或关闭一个已学会的自定义技能，成功返回 true。没有玩家（标题画面等）、id 不是自定义技能或技能还没学会时返回 false。</summary>
        public static bool SetSkillEnabled(string skillId, bool enabled) =>
            AddonRuntime.SetSkillEnabled(skillId, enabled);

        /// <summary>让玩家学会或忘掉一个自定义技能，成功返回 true。没有玩家（标题画面等）或 id 不是自定义技能时返回 false。</summary>
        public static bool SetSkillObtained(string skillId, bool obtained) =>
            AddonRuntime.SetSkillObtained(skillId, obtained);

        /// <summary>技能开着且 Behavior 实现了 <see cref="ISkillTriggerBehavior"/> 时调用其 Trigger 并返回 true；效果同玩家按下触发键，但不看玩家能否操作。</summary>
        public static bool TriggerSkill(string skillId) => AddonRuntime.TriggerSkill(skillId);

        /// <summary>把扩展杖装到玩家身上。需要已进入游戏（有玩家）；id 不是杖或等级不在 0 到 4 时返回 false。</summary>
        public static bool EquipStaff(string itemId, int grade = 0) => AddonRuntime.EquipStaff(itemId, grade);
    }
}
