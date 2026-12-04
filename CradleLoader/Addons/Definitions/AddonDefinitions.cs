using System;
using System.Reflection;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Definitions
{
    public abstract class AddonDefinition
    {
        protected AddonDefinition(string id, Type behaviorType, Assembly providerAssembly)
        {
            Id = id;
            BehaviorType = behaviorType;
            ProviderAssembly = providerAssembly;
        }

        public string Id { get; }

        public Type BehaviorType { get; }

        public Assembly ProviderAssembly { get; }

        /// <summary>
        /// 模组 Res 里的图片当图标（生成代码写成 <c>() =&gt; Icons.Potion</c> 这样的 <c>[CLResource]</c> 字段）。
        /// 装进游戏时才取；取到 null（文件没加载）或放不进图集时，退回 Icon 文本和默认图标的规则（见各 Adapter）。
        /// </summary>
        public Func<XX.MImage> IconImage { get; internal set; }
    }

    public sealed class ItemDefinition : AddonDefinition, IItemDescriptor
    {
        internal ItemDefinition(
            string id,
            string nameKey,
            string descriptionKey,
            string icon,
            string color,
            int price,
            int stackLimit,
            string category,
            Type behaviorType,
            Assembly providerAssembly)
            : base(id, behaviorType, providerAssembly)
        {
            NameKey = nameKey;
            DescriptionKey = descriptionKey;
            Icon = icon;
            Color = color;
            Price = price;
            StackLimit = stackLimit;
            Category = category;
        }

        public string NameKey { get; }

        public string DescriptionKey { get; }

        public string Icon { get; }

        /// <summary>图标颜色（见 <see cref="AddonColor"/>），空串时用原版按图标给的颜色。</summary>
        public string Color { get; }

        public int Price { get; }

        public int StackLimit { get; }

        public string Category { get; }

        public ContentOrigin Origin => ContentOrigin.Addon;

        public string NativeKey => null;

        public bool IsReadOnly => false;

        public bool IsVirtual => false;
    }

    public sealed class PluginDefinition : AddonDefinition, IPluginDescriptor
    {
        internal PluginDefinition(
            string id,
            string itemId,
            string titleKey,
            string descriptionKey,
            string icon,
            int cost,
            Type behaviorType,
            Assembly providerAssembly)
            : base(id, behaviorType, providerAssembly)
        {
            ItemId = itemId;
            TitleKey = titleKey;
            DescriptionKey = descriptionKey;
            Icon = icon;
            Cost = cost;
        }

        public string ItemId { get; }

        public string TitleKey { get; }

        public string DescriptionKey { get; }

        public string Icon { get; }

        public int Cost { get; }

        public ContentOrigin Origin => ContentOrigin.Addon;
        public string NativeKey => null;
        public bool IsReadOnly => false;
    }

    public sealed class SkillDefinition : AddonDefinition, ISkillDescriptor
    {
        internal SkillDefinition(
            string id,
            string itemId,
            string titleKey,
            string descriptionKey,
            string icon,
            AddonSkillUnlockPolicy unlock,
            AddonSkillTab tab,
            string triggerKey,
            Type behaviorType,
            Assembly providerAssembly)
            : base(id, behaviorType, providerAssembly)
        {
            ItemId = itemId;
            TitleKey = titleKey;
            DescriptionKey = descriptionKey;
            Icon = icon;
            Unlock = unlock;
            Tab = tab;
            TriggerKey = triggerKey;
        }

        /// <summary>触发键组合（格式见 <see cref="AddonSkillKeys"/>），空串表示不能按键触发。</summary>
        public string TriggerKey { get; }

        /// <summary>技能菜单里列在哪个分页。</summary>
        public AddonSkillTab Tab { get; }

        public string ItemId { get; }

        public string TitleKey { get; }

        public string DescriptionKey { get; }

        public string Icon { get; }

        public AddonSkillUnlockPolicy Unlock { get; }

        public ContentOrigin Origin => ContentOrigin.Addon;
        public string NativeKey => null;
        public bool IsReadOnly => false;
    }

    public sealed class ItemDefinitionBuilder
    {
        private readonly string id;
        private string nameKey = string.Empty;
        private string descriptionKey = string.Empty;
        private string icon = string.Empty;
        private string color = string.Empty;
        private int price;
        private int stackLimit = 1;
        private string category = "Other";
        private Type behaviorType;
        private Assembly providerAssembly;
        private Func<XX.MImage> iconImage;

        public ItemDefinitionBuilder(string id) => this.id = id;

        public ItemDefinitionBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        public ItemDefinitionBuilder SetPresentation(string nameKey, string descriptionKey, string icon)
        {
            this.nameKey = nameKey ?? string.Empty;
            this.descriptionKey = descriptionKey ?? string.Empty;
            this.icon = icon ?? string.Empty;
            return this;
        }

        /// <summary>图标颜色，<c>#RRGGBB</c> 或 <c>#AARRGGBB</c>；空串用原版按图标给的颜色。</summary>
        public ItemDefinitionBuilder SetColor(string value)
        {
            color = value ?? string.Empty;
            return this;
        }

        public ItemDefinitionBuilder SetInventory(int price, int stackLimit, string category)
        {
            this.price = price;
            this.stackLimit = stackLimit;
            this.category = category ?? string.Empty;
            return this;
        }

        /// <summary>用模组 Res 里的图片当图标，见 <see cref="AddonDefinition.IconImage"/>。</summary>
        public ItemDefinitionBuilder SetIconImage(Func<XX.MImage> image)
        {
            iconImage = image;
            return this;
        }

        public ItemDefinitionBuilder SetBehavior(Type type)
        {
            behaviorType = type;
            return this;
        }

        public ItemDefinition Build()
        {
            AddonDefinitionGuard.Validate(id, providerAssembly, behaviorType, typeof(IItemBehavior));
            if (price < 0 || stackLimit < 1)
            {
                throw new AddonDefinitionException("Item '" + id + "' has invalid inventory values.");
            }

            if (!AddonColor.IsValidOptional(color))
            {
                throw new AddonDefinitionException("Item '" + id + "' has an invalid color '" + color + "'.");
            }

            var definition = new ItemDefinition(
                id, nameKey, descriptionKey, icon, color, price, stackLimit, category, behaviorType, providerAssembly);
            definition.IconImage = iconImage;
            return definition;
        }
    }

    /// <summary>三种定义 Builder 共用的校验：id、来源程序集，以及 Behavior 是否实现了对应契约。</summary>
    internal static class AddonDefinitionGuard
    {
        internal static void Validate(
            string id,
            Assembly providerAssembly,
            Type behaviorType,
            Type behaviorContract)
        {
            if (!AddonIdentifier.IsValidId(id))
            {
                throw new AddonDefinitionException("'" + id + "' is not a valid Addons id.");
            }

            if (providerAssembly == null)
            {
                throw new AddonDefinitionException("Definition '" + id + "' has no provider assembly.");
            }

            if (behaviorType != null && !behaviorContract.IsAssignableFrom(behaviorType))
            {
                throw new AddonDefinitionException(
                    "Behavior '" + behaviorType.FullName + "' for '" + id + "' must implement " +
                    behaviorContract.FullName + ".");
            }
        }
    }

    public sealed class PluginDefinitionBuilder
    {
        private readonly string id;
        private string itemId = string.Empty;
        private string titleKey = string.Empty;
        private string descriptionKey = string.Empty;
        private string icon = string.Empty;
        private int cost = 1;
        private Type behaviorType;
        private Assembly providerAssembly;
        private Func<XX.MImage> iconImage;

        public PluginDefinitionBuilder(string id) => this.id = id;

        public PluginDefinitionBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        public PluginDefinitionBuilder SetOwnerItem(string value)
        {
            itemId = value ?? string.Empty;
            return this;
        }

        public PluginDefinitionBuilder SetPresentation(string title, string description, string iconValue)
        {
            titleKey = title ?? string.Empty;
            descriptionKey = description ?? string.Empty;
            icon = iconValue ?? string.Empty;
            return this;
        }

        public PluginDefinitionBuilder SetCost(int value)
        {
            cost = value;
            return this;
        }

        /// <summary>用模组 Res 里的图片当图标，见 <see cref="AddonDefinition.IconImage"/>。</summary>
        public PluginDefinitionBuilder SetIconImage(Func<XX.MImage> image)
        {
            iconImage = image;
            return this;
        }

        public PluginDefinitionBuilder SetBehavior(Type type)
        {
            behaviorType = type;
            return this;
        }

        public PluginDefinition Build()
        {
            AddonDefinitionGuard.Validate(id, providerAssembly, behaviorType, typeof(IPluginBehavior));
            if (!AddonIdentifier.IsValidId(itemId))
            {
                throw new AddonDefinitionException("Plugin '" + id + "' has an invalid owner item id.");
            }

            if (cost < 0)
            {
                throw new AddonDefinitionException("Plugin '" + id + "' has a negative slot cost.");
            }

            var definition = new PluginDefinition(
                id, itemId, titleKey, descriptionKey, icon, cost, behaviorType, providerAssembly);
            definition.IconImage = iconImage;
            return definition;
        }
    }

    public sealed class SkillDefinitionBuilder
    {
        private readonly string id;
        private string itemId = string.Empty;
        private string titleKey = string.Empty;
        private string descriptionKey = string.Empty;
        private string icon = string.Empty;
        private AddonSkillUnlockPolicy unlock = AddonSkillUnlockPolicy.ConsumeOwnerItem;
        private AddonSkillTab tab = AddonSkillTab.Attack;
        private string triggerKey = string.Empty;
        private Type behaviorType;
        private Assembly providerAssembly;
        private Func<XX.MImage> iconImage;

        public SkillDefinitionBuilder(string id) => this.id = id;

        public SkillDefinitionBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        public SkillDefinitionBuilder SetOwnerItem(string value)
        {
            itemId = value ?? string.Empty;
            return this;
        }

        public SkillDefinitionBuilder SetPresentation(string title, string description, string iconValue)
        {
            titleKey = title ?? string.Empty;
            descriptionKey = description ?? string.Empty;
            icon = iconValue ?? string.Empty;
            return this;
        }

        public SkillDefinitionBuilder SetUnlock(AddonSkillUnlockPolicy value)
        {
            unlock = value;
            return this;
        }

        /// <summary>技能菜单里列在哪个分页，默认 Attack。</summary>
        public SkillDefinitionBuilder SetTab(AddonSkillTab value)
        {
            tab = value;
            return this;
        }

        /// <summary>按这个键触发（见 <see cref="AddonSkillKeys"/>）；Behavior 要实现 <see cref="ISkillTriggerBehavior"/>。</summary>
        public SkillDefinitionBuilder SetTriggerKey(string value)
        {
            triggerKey = (value ?? string.Empty).Trim();
            return this;
        }

        /// <summary>用模组 Res 里的图片当图标，见 <see cref="AddonDefinition.IconImage"/>。</summary>
        public SkillDefinitionBuilder SetIconImage(Func<XX.MImage> image)
        {
            iconImage = image;
            return this;
        }

        public SkillDefinitionBuilder SetBehavior(Type type)
        {
            behaviorType = type;
            return this;
        }

        public SkillDefinition Build()
        {
            AddonDefinitionGuard.Validate(id, providerAssembly, behaviorType,
                triggerKey.Length > 0 ? typeof(ISkillTriggerBehavior) : typeof(ISkillBehavior));
            if (!AddonSkillKeys.IsValidOptional(triggerKey))
            {
                throw new AddonDefinitionException("Skill '" + id + "' has an unknown trigger key '" + triggerKey + "'.");
            }

            if (triggerKey.Length > 0 && behaviorType == null)
            {
                throw new AddonDefinitionException("Skill '" + id + "' has a trigger key but no behavior with Trigger.");
            }

            if (!AddonIdentifier.IsValidId(itemId))
            {
                throw new AddonDefinitionException("Skill '" + id + "' has an invalid owner item id.");
            }

            if (!Enum.IsDefined(typeof(AddonSkillUnlockPolicy), unlock))
            {
                throw new AddonDefinitionException("Skill '" + id + "' has an unknown unlock policy.");
            }

            if (!Enum.IsDefined(typeof(AddonSkillTab), tab))
            {
                throw new AddonDefinitionException("Skill '" + id + "' has an unknown Skills menu tab.");
            }

            var definition = new SkillDefinition(
                id, itemId, titleKey, descriptionKey, icon, unlock, tab, triggerKey, behaviorType, providerAssembly);
            definition.IconImage = iconImage;
            return definition;
        }
    }

    public sealed class AddonDefinitionException : Exception
    {
        public AddonDefinitionException(string message) : base(message) { }
    }
}
