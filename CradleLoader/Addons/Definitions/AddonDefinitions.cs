using System;
using System.Collections.Generic;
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

    /// <summary>
    /// 物品的使用效果（<c>.citem</c> 的 <c>Use</c>），只读。见 <see cref="AddonItemEffects"/>。数值为 null 表示不用这个效果。
    /// </summary>
    public sealed class ItemUseEffect
    {
        internal ItemUseEffect(
            int? hp,
            int? mpCrack,
            int? mp,
            int? ep,
            IReadOnlyList<string> cure,
            IReadOnlyList<string> apply,
            int applyLevel,
            float gradeMultiplier)
        {
            Hp = hp;
            MpCrack = mpCrack;
            Mp = mp;
            Ep = ep;
            Cure = cure;
            Apply = apply;
            ApplyLevel = applyLevel;
            GradeMultiplier = gradeMultiplier;
        }

        /// <summary>回复 HP；负数减少 HP。</summary>
        public int? Hp { get; }

        /// <summary>修复 MP 槽的裂痕。</summary>
        public int? MpCrack { get; }

        /// <summary>回复 MP；负数消耗 MP。</summary>
        public int? Mp { get; }

        /// <summary>提高 EP；负数降低 EP。原版 CURE_EP 取的是它的相反数。</summary>
        public int? Ep { get; }

        /// <summary>解除的状态名，按 <see cref="AddonItemEffects.Statuses"/> 的顺序。</summary>
        public IReadOnlyList<string> Cure { get; }

        /// <summary>施加的状态名，按 <see cref="AddonItemEffects.Statuses"/> 的顺序。</summary>
        public IReadOnlyList<string> Apply { get; }

        /// <summary>施加状态的强度（SER_APPLY 的数值），只在 <see cref="Apply"/> 非空时有意义。</summary>
        public int ApplyLevel { get; }

        /// <summary>最高品质（grade 4）时的倍率；品质 0 时每个数值为 ×1。</summary>
        public float GradeMultiplier { get; }
    }

    /// <summary>烹饪信息，只读：物品作为食材的类型，以及用它做的菜带的效果。</summary>
    public sealed class ItemCookingInfo
    {
        internal ItemCookingInfo(string type, int fullness, IReadOnlyList<KeyValuePair<string, int>> effects)
        {
            Type = type;
            Fullness = fullness;
            Effects = effects;
        }

        /// <summary>食材类型，见 <see cref="AddonItemEffects.CookingTypes"/>。</summary>
        public string Type { get; }

        /// <summary>用它做的菜带来的饱腹度。</summary>
        public int Fullness { get; }

        /// <summary>料理效果的名字和数值，按写的顺序。</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Effects { get; }
    }

    /// <summary>法杖信息，只读。属性见 <see cref="AddonStaffStats"/>。</summary>
    public sealed class ItemStaffInfo
    {
        internal ItemStaffInfo(
            IReadOnlyDictionary<string, float[]> stats,
            uint colorArgb,
            float headX,
            float headY,
            string glowPath,
            Func<XX.MImage> lookImage)
        {
            Stats = stats;
            ColorArgb = colorArgb;
            HeadX = headX;
            HeadY = headY;
            GlowPath = glowPath;
            LookImage = lookImage;
        }

        /// <summary>属性名到值（1 或 2 个数，品质 0 和品质 4 各一个；写一个数时各品质相同）。没有的属性是 ×1。</summary>
        public IReadOnlyDictionary<string, float[]> Stats { get; }

        /// <summary>光效颜色，0xAARRGGBB。</summary>
        public uint ColorArgb { get; }

        /// <summary>法杖头沿杖身的位置，像素，越大越靠近杖尖。</summary>
        public float HeadX { get; }

        /// <summary>法杖头垂直于杖身的位置，像素。</summary>
        public float HeadY { get; }

        /// <summary>光效形状，见 <see cref="AddonStaffStats.TryParseGlowPath"/>；空串是原版的圆形光效。</summary>
        public string GlowPath { get; }

        /// <summary>法杖图片；为 null 时用默认法杖的外观。</summary>
        public Func<XX.MImage> LookImage { get; }
    }

    /// <summary>手雷信息，只读。<see cref="Type"/> 是 <see cref="AddonGrenadeTypes"/> 里的名字；数值的写法见 <see cref="AddonGradeValues"/>。</summary>
    public sealed class ItemGrenadeInfo
    {
        internal ItemGrenadeInfo(string type, float[] damage, float[] mpDamage, float[] radius, uint? colorArgb)
        {
            Type = type;
            Damage = damage;
            MpDamage = mpDamage;
            Radius = radius;
            ColorArgb = colorArgb;
        }

        /// <summary>手雷类型：<c>Fire</c>、<c>Stun</c> 或 <c>Magic</c>。</summary>
        public string Type { get; }

        /// <summary>HP 伤害，1 或 2 个数，品质 0 和品质 4 各一个；只有一个数时各品质相同。</summary>
        public float[] Damage { get; }

        /// <summary>MP 伤害，写法同 <see cref="Damage"/>。</summary>
        public float[] MpDamage { get; }

        /// <summary>爆炸半径，单位是格，写法同 <see cref="Damage"/>，每个数都大于 0。</summary>
        public float[] Radius { get; }

        /// <summary>瞄准弧线和爆炸圈的颜色，0xAARRGGBB；null 时用游戏里该类型的颜色。</summary>
        public uint? ColorArgb { get; }
    }

    /// <summary>宝箱信息，只读。奖品表的写法见 <see cref="AddonChestPrizes"/>。</summary>
    public sealed class ItemChestInfo
    {
        internal ItemChestInfo(bool rare, uint colorArgb, IReadOnlyList<AddonChestPrize> prizes)
        {
            Rare = rare;
            ColorArgb = colorArgb;
            Prizes = prizes;
        }

        /// <summary>稀有宝箱（原版 is_rare）。</summary>
        public bool Rare { get; }

        /// <summary>宝箱颜色，0xAARRGGBB。</summary>
        public uint ColorArgb { get; }

        /// <summary>奖品表，至少一行；开箱时按 <see cref="AddonChestPrize.Weight"/> 随机选一行。</summary>
        public IReadOnlyList<AddonChestPrize> Prizes { get; }
    }

    /// <summary>食物信息，只读。效果的写法见 <see cref="AddonFoodEffects"/>。</summary>
    public sealed class ItemFoodInfo
    {
        internal ItemFoodInfo(
            int fullness,
            IReadOnlyList<KeyValuePair<string, int>> effects,
            bool drink,
            bool edibleInBattle,
            bool rots,
            float digestRate)
        {
            Fullness = fullness;
            Effects = effects;
            Drink = drink;
            EdibleInBattle = edibleInBattle;
            Rots = rots;
            DigestRate = digestRate;
        }

        /// <summary>吃下后填进胃的量，1 到 <see cref="AddonFoodEffects.MaxFullness"/>。</summary>
        public int Fullness { get; }

        /// <summary>这道食物的效果名和等级，按写的顺序。</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Effects { get; }

        /// <summary>喝下去而不是吃下去。</summary>
        public bool Drink { get; }

        /// <summary>战斗中能吃；饮料总能喝。</summary>
        public bool EdibleInBattle { get; }

        /// <summary>会变质。</summary>
        public bool Rots { get; }

        /// <summary>消化速度的倍数，大于 0。</summary>
        public float DigestRate { get; }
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
            ItemUseEffect useEffect,
            ItemCookingInfo cooking,
            AddonItemKind kind,
            ItemStaffInfo staff,
            ItemGrenadeInfo grenade,
            ItemChestInfo chest,
            ItemFoodInfo food,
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
            UseEffect = useEffect;
            Cooking = cooking;
            Kind = kind;
            Staff = staff;
            Grenade = grenade;
            Chest = chest;
            Food = food;
        }

        public string NameKey { get; }

        public string DescriptionKey { get; }

        public string Icon { get; }

        /// <summary>图标颜色（见 <see cref="AddonColor"/>），空串时用原版按图标给的颜色。</summary>
        public string Color { get; }

        public int Price { get; }

        public int StackLimit { get; }

        public string Category { get; }

        /// <summary>使用效果，没有时为 null。</summary>
        public ItemUseEffect UseEffect { get; }

        /// <summary>烹饪信息，物品不是食材时为 null。</summary>
        public ItemCookingInfo Cooking { get; }

        /// <summary>物品种类，见 <see cref="AddonItemKind"/>。</summary>
        public AddonItemKind Kind { get; }

        /// <summary>法杖信息，<see cref="Kind"/> 不是 <c>Staff</c> 时为 null。</summary>
        public ItemStaffInfo Staff { get; }

        /// <summary>手雷信息，<see cref="Kind"/> 不是 <c>Grenade</c> 时为 null。</summary>
        public ItemGrenadeInfo Grenade { get; }

        /// <summary>宝箱信息，<see cref="Kind"/> 不是 <c>Chest</c> 时为 null。</summary>
        public ItemChestInfo Chest { get; }

        /// <summary>食物信息，<see cref="Kind"/> 不是 <c>Food</c> 时为 null。</summary>
        public ItemFoodInfo Food { get; }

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
        private ItemUseEffect useEffect;
        private ItemCookingInfo cooking;
        private AddonItemKind kind = AddonItemKind.Item;
        private string staffStats;
        private string staffColor = AddonStaffStats.DefaultColor;
        private float staffHeadX;
        private float staffHeadY;
        private string staffGlowPath = string.Empty;
        private Func<XX.MImage> staffLook;
        private string grenadeType;
        private string grenadeDamage;
        private string grenadeMpDamage;
        private string grenadeRadius;
        private string grenadeColor = string.Empty;
        private bool chestRare;
        private string chestColor = AddonChestPrizes.DefaultColor;
        private string chestPrizes = string.Empty;
        private int foodFullness = 4;
        private string foodEffects = string.Empty;
        private bool foodDrink;
        private bool foodEdibleInBattle;
        private bool foodRots;
        private float foodDigestRate = 1f;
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

        /// <summary>
        /// 使用效果，见 <see cref="ItemUseEffect"/>。数值为 null 表示不用这个效果；<paramref name="cure"/>、<paramref name="apply"/> 用 <c>|</c> 连接状态名，
        /// 写法见 <see cref="AddonItemEffects"/>。全部为空时没有使用效果。
        /// </summary>
        public ItemDefinitionBuilder SetUseEffect(
            int? hp,
            int? mpCrack,
            int? mp,
            int? ep,
            string cure,
            string apply,
            int applyLevel,
            float gradeMultiplier)
        {
            string[] statusNames = AddonItemEffects.Names(AddonItemEffects.Statuses);
            if (!AddonItemEffects.TryParseList(cure, statusNames, out string[] cureNames))
            {
                throw UnknownStatus(cure);
            }

            if (!AddonItemEffects.TryParseList(apply, statusNames, out string[] applyNames))
            {
                throw UnknownStatus(apply);
            }

            int used = (hp == null ? 0 : 1) + (mpCrack == null ? 0 : 1) + (mp == null ? 0 : 1) + (ep == null ? 0 : 1) +
                (cureNames.Length == 0 ? 0 : 1) + (applyNames.Length == 0 ? 0 : 1);

            if (float.IsNaN(gradeMultiplier) || float.IsInfinity(gradeMultiplier) || gradeMultiplier < 0)
            {
                throw new AddonDefinitionException("Item '" + id + "' has an invalid grade multiplier.");
            }

            if (used == 0)
            {
                useEffect = null;
            }
            else
            {
                useEffect = new ItemUseEffect(hp, mpCrack, mp, ep, cureNames, applyNames, applyLevel, gradeMultiplier);
            }

            return this;
        }

        /// <summary>
        /// 烹饪信息，见 <see cref="ItemCookingInfo"/>。<paramref name="type"/> 为空时不是食材；
        /// <paramref name="effects"/> 的写法见 <see cref="AddonItemEffects.TryParseCookingEffects"/>。
        /// </summary>
        public ItemDefinitionBuilder SetCooking(string type, int fullness, string effects)
        {
            string typeName = (type ?? string.Empty).Trim();
            if (typeName.Length == 0)
            {
                cooking = null;
                return this;
            }

            if (Array.IndexOf(AddonItemEffects.Names(AddonItemEffects.CookingTypes), typeName) < 0)
            {
                throw new AddonDefinitionException("Item '" + id + "' has an unknown ingredient type '" + typeName + "'.");
            }

            if (fullness < 0)
            {
                throw new AddonDefinitionException("Item '" + id + "' has a negative fullness.");
            }

            if (!AddonItemEffects.TryParseCookingEffects(effects, out KeyValuePair<string, int>[] cookingEffects))
            {
                throw new AddonDefinitionException("Item '" + id + "' has unknown cooking effects '" + effects + "'.");
            }

            cooking = new ItemCookingInfo(typeName, fullness, cookingEffects);
            return this;
        }

        /// <summary>物品种类，默认 <see cref="AddonItemKind.Item"/>。Staff 时使用 <see cref="SetStaff"/> 和 <see cref="SetStaffLook"/> 的设置，Grenade 时使用 <see cref="SetGrenade"/> 的设置，Chest 时使用 <see cref="SetChest"/> 的设置，Food 时使用 <see cref="SetFood"/> 的设置。</summary>
        public ItemDefinitionBuilder SetKind(AddonItemKind value)
        {
            kind = value;
            return this;
        }

        /// <summary>
        /// 法杖属性，见 <see cref="AddonStaffStats"/>：<paramref name="stats"/> 形如 <c>NearPower=1 1.4;FarPower=1 1.6</c>，
        /// <paramref name="color"/> 为 <c>#RRGGBB</c> 或 <c>#AARRGGBB</c>。只在 Kind 为 Staff 时使用，Build 时校验。
        /// </summary>
        public ItemDefinitionBuilder SetStaff(string stats, string color, float headX, float headY, string glowPath)
        {
            staffStats = stats ?? string.Empty;
            staffColor = color ?? string.Empty;
            staffHeadX = headX;
            staffHeadY = headY;
            staffGlowPath = glowPath ?? string.Empty;
            return this;
        }

        /// <summary>法杖的图片，见 <see cref="ItemStaffInfo.LookImage"/>。只在 Kind 为 Staff 时使用。</summary>
        public ItemDefinitionBuilder SetStaffLook(Func<XX.MImage> image)
        {
            staffLook = image;
            return this;
        }

        /// <summary>
        /// 手雷信息，见 <see cref="ItemGrenadeInfo"/>。<paramref name="type"/> 为 <c>Fire</c>、<c>Stun</c> 或 <c>Magic</c>，为 null 时是 Fire；
        /// 数值为 null 时用该类型的默认值（见 <see cref="AddonGrenadeTypes"/>）；<paramref name="color"/> 为空时用游戏里的颜色。
        /// 只在 Kind 为 Grenade 时使用，Build 时校验。
        /// </summary>
        public ItemDefinitionBuilder SetGrenade(string type, string damage, string mpDamage, string radius, string color)
        {
            grenadeType = type;
            grenadeDamage = damage;
            grenadeMpDamage = mpDamage;
            grenadeRadius = radius;
            grenadeColor = color ?? string.Empty;
            return this;
        }

        /// <summary>
        /// 宝箱信息，见 <see cref="ItemChestInfo"/>。<paramref name="prizes"/> 的写法见 <see cref="AddonChestPrizes"/>，至少要有一行。
        /// 只在 Kind 为 Chest 时使用，Build 时校验。
        /// </summary>
        public ItemDefinitionBuilder SetChest(bool rare, string color, string prizes)
        {
            chestRare = rare;
            chestColor = color ?? string.Empty;
            chestPrizes = prizes ?? string.Empty;
            return this;
        }

        /// <summary>
        /// 食物信息，见 <see cref="ItemFoodInfo"/>。<paramref name="effects"/> 的写法见 <see cref="AddonFoodEffects"/>。
        /// 只在 Kind 为 Food 时使用，Build 时校验。
        /// </summary>
        public ItemDefinitionBuilder SetFood(int fullness, string effects, bool drink, bool edibleInBattle, bool rots, float digestRate)
        {
            foodFullness = fullness;
            foodEffects = effects ?? string.Empty;
            foodDrink = drink;
            foodEdibleInBattle = edibleInBattle;
            foodRots = rots;
            foodDigestRate = digestRate;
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
            if (kind == AddonItemKind.Chest && behaviorType != null)
            {
                throw new AddonDefinitionException("Item '" + id + "' is a chest; chests don't run code.");
            }

            AddonDefinitionGuard.Validate(
                id,
                providerAssembly,
                behaviorType,
                kind == AddonItemKind.Grenade ? typeof(IGrenadeBehavior)
                    : kind == AddonItemKind.Food ? typeof(IFoodBehavior)
                    : typeof(IItemBehavior));
            if (price < 0 || stackLimit < 1)
            {
                throw new AddonDefinitionException("Item '" + id + "' has invalid inventory values.");
            }

            if (!AddonColor.IsValidOptional(color))
            {
                throw new AddonDefinitionException("Item '" + id + "' has an invalid color '" + color + "'.");
            }

            if (!Enum.IsDefined(typeof(AddonItemKind), kind))
            {
                throw new AddonDefinitionException("Item '" + id + "' has an unknown kind '" + kind + "'.");
            }

            ItemStaffInfo staff = kind == AddonItemKind.Staff ? BuildStaff() : null;
            ItemGrenadeInfo grenade = kind == AddonItemKind.Grenade ? BuildGrenade() : null;
            ItemChestInfo chest = kind == AddonItemKind.Chest ? BuildChest() : null;
            ItemFoodInfo food = kind == AddonItemKind.Food ? BuildFood() : null;
            var definition = new ItemDefinition(
                id, nameKey, descriptionKey, icon, color, price, stackLimit, category,
                useEffect, cooking, kind, staff, grenade, chest, food, behaviorType, providerAssembly);
            definition.IconImage = iconImage;
            return definition;
        }

        private ItemStaffInfo BuildStaff()
        {
            string statsText = staffStats ?? DefaultStaffStats();
            if (!AddonStaffStats.TryParseStats(statsText, out Dictionary<string, float[]> stats))
            {
                throw new AddonDefinitionException("Item '" + id + "' has invalid staff stats '" + statsText + "'.");
            }

            if (!AddonColor.TryParse(staffColor, out uint argb))
            {
                throw new AddonDefinitionException("Item '" + id + "' has an invalid staff color '" + staffColor + "'.");
            }

            if (!IsFinite(staffHeadX) || !IsFinite(staffHeadY))
            {
                throw new AddonDefinitionException("Item '" + id + "' has an invalid staff head position.");
            }

            if (!AddonStaffStats.TryParseGlowPath(staffGlowPath, out string pathError))
            {
                throw new AddonDefinitionException("Item '" + id + "' has an invalid staff glow path. " + pathError);
            }

            return new ItemStaffInfo(stats, argb, staffHeadX, staffHeadY, staffGlowPath, staffLook);
        }

        private ItemGrenadeInfo BuildGrenade()
        {
            string typeName = grenadeType ?? AddonGrenadeTypes.DefaultType;
            AddonGrenadeType type = AddonGrenadeTypes.Find(typeName);
            if (type == null)
            {
                throw new AddonDefinitionException("Item '" + id + "' has an unknown grenade type '" + typeName + "'.");
            }

            float[] damage = ParseGrenadeNumbers(grenadeDamage ?? type.Damage, "damage");
            float[] mpDamage = ParseGrenadeNumbers(grenadeMpDamage ?? type.MpDamage, "MP damage");
            float[] radius = ParseGrenadeNumbers(grenadeRadius ?? type.Radius, "radius");
            foreach (float value in radius)
            {
                if (value <= 0)
                {
                    throw new AddonDefinitionException("Item '" + id + "' has a grenade radius that must be above 0.");
                }
            }

            uint? colorArgb = null;
            if (!string.IsNullOrWhiteSpace(grenadeColor))
            {
                if (!AddonColor.TryParse(grenadeColor, out uint argb))
                {
                    throw new AddonDefinitionException("Item '" + id + "' has an invalid grenade color '" + grenadeColor + "'.");
                }

                colorArgb = argb;
            }

            return new ItemGrenadeInfo(type.Name, damage, mpDamage, radius, colorArgb);
        }

        private float[] ParseGrenadeNumbers(string text, string what)
        {
            if (!AddonGradeValues.TryParse(text, out float[] values) || values.Length == 0)
            {
                throw new AddonDefinitionException("Item '" + id + "' has an invalid grenade " + what + " '" + text + "'.");
            }

            return values;
        }

        private ItemChestInfo BuildChest()
        {
            if (!AddonChestPrizes.TryParse(chestPrizes, out List<AddonChestPrize> prizes, out string prizeError))
            {
                throw new AddonDefinitionException("Item '" + id + "' has invalid chest prizes. " + prizeError);
            }

            if (prizes.Count == 0)
            {
                throw new AddonDefinitionException("Item '" + id + "' is a chest with no prizes.");
            }

            if (!AddonColor.TryParse(chestColor, out uint argb))
            {
                throw new AddonDefinitionException("Item '" + id + "' has an invalid chest color '" + chestColor + "'.");
            }

            return new ItemChestInfo(chestRare, argb, prizes);
        }

        private ItemFoodInfo BuildFood()
        {
            if (foodFullness < 1 || foodFullness > AddonFoodEffects.MaxFullness)
            {
                throw new AddonDefinitionException(
                    "Item '" + id + "' has a fullness outside 1 to " + AddonFoodEffects.MaxFullness + ".");
            }

            if (!AddonFoodEffects.TryParse(foodEffects, out List<KeyValuePair<string, int>> effects, out string effectError))
            {
                throw new AddonDefinitionException("Item '" + id + "' has invalid food effects. " + effectError);
            }

            if (!IsFinite(foodDigestRate) || foodDigestRate <= 0)
            {
                throw new AddonDefinitionException("Item '" + id + "' has a digest rate that must be above 0.");
            }

            return new ItemFoodInfo(foodFullness, effects, foodDrink, foodEdibleInBattle, foodRots, foodDigestRate);
        }

        /// <summary>没调过 SetStaff 时用的属性：每个有默认值的属性取默认值。</summary>
        private static string DefaultStaffStats()
        {
            var defaults = new List<KeyValuePair<string, string>>();
            foreach (AddonStaffStat stat in AddonStaffStats.All)
            {
                defaults.Add(new KeyValuePair<string, string>(stat.Name, stat.Default));
            }

            return AddonStaffStats.ComposeStats(defaults);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private AddonDefinitionException UnknownStatus(string value) =>
            new AddonDefinitionException("Item '" + id + "' has an unknown status '" + value + "'.");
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
