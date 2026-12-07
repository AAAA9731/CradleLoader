using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Definitions
{
    /// <summary>Base class of definitions, read-only after construction.</summary>
    public abstract class AddonDefinition
    {
        /// <summary>Builds the common part of a definition; called by subclasses.</summary>
        protected AddonDefinition(string id, Type behaviorType, Assembly providerAssembly)
        {
            Id = id;
            BehaviorType = behaviorType;
            ProviderAssembly = providerAssembly;
        }

        /// <summary>The definition id; see <see cref="AddonIdentifier"/> for the format.</summary>
        public string Id { get; }

        /// <summary>The type holding the callbacks (the class in <c>X.citem.cs</c> next to the definition file); null when there are no callbacks.</summary>
        public Type BehaviorType { get; }

        /// <summary>The assembly that defines it, i.e. the mod's dll.</summary>
        public Assembly ProviderAssembly { get; }

        /// <summary>
        /// An image from the mod's Res used as the icon (generated code writes it as a <c>[CLResource]</c> field like <c>() =&gt; Icons.Potion</c>).
        /// Fetched only when installed into the game; if it returns null (file not loaded) or does not fit in the atlas, the Icon text and default icon rules apply (see each Adapter).
        /// </summary>
        public Func<XX.MImage> IconImage { get; internal set; }
    }

    /// <summary>
    /// The item's use effects (<c>Use</c> in <c>.citem</c>), read-only. See <see cref="AddonItemEffects"/>. A null value means the effect is not used.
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

        /// <summary>Restores HP; negative reduces HP.</summary>
        public int? Hp { get; }

        /// <summary>Repairs cracks in the MP gauge.</summary>
        public int? MpCrack { get; }

        /// <summary>Restores MP; negative consumes MP.</summary>
        public int? Mp { get; }

        /// <summary>Raises EP; negative lowers EP. The game's CURE_EP takes its negation.</summary>
        public int? Ep { get; }

        /// <summary>Names of statuses cured, in the order of <see cref="AddonItemEffects.Statuses"/>.</summary>
        public IReadOnlyList<string> Cure { get; }

        /// <summary>Names of statuses applied, in the order of <see cref="AddonItemEffects.Statuses"/>.</summary>
        public IReadOnlyList<string> Apply { get; }

        /// <summary>Strength of the applied statuses (the SER_APPLY value); only meaningful when <see cref="Apply"/> is not empty.</summary>
        public int ApplyLevel { get; }

        /// <summary>Multiplier at the highest grade (grade 4); at grade 0 every value is ×1.</summary>
        public float GradeMultiplier { get; }
    }

    /// <summary>Cooking info, read-only: the item's ingredient type and the effects of dishes made with it.</summary>
    public sealed class ItemCookingInfo
    {
        internal ItemCookingInfo(string type, int fullness, IReadOnlyList<KeyValuePair<string, int>> effects)
        {
            Type = type;
            Fullness = fullness;
            Effects = effects;
        }

        /// <summary>Ingredient type; see <see cref="AddonItemEffects.CookingTypes"/>.</summary>
        public string Type { get; }

        /// <summary>Fullness that dishes made with it give.</summary>
        public int Fullness { get; }

        /// <summary>Names and values of the dish effects, in the order written.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Effects { get; }
    }

    /// <summary>Staff info, read-only. See <see cref="AddonStaffStats"/> for the attributes.</summary>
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

        /// <summary>Attribute name to value (1 or 2 numbers: one for grade 0 and one for grade 4; with one number every grade is the same). Missing attributes are ×1.</summary>
        public IReadOnlyDictionary<string, float[]> Stats { get; }

        /// <summary>Glow color, 0xAARRGGBB.</summary>
        public uint ColorArgb { get; }

        /// <summary>Position of the staff head along the shaft, in pixels; larger is closer to the tip.</summary>
        public float HeadX { get; }

        /// <summary>Position of the staff head perpendicular to the shaft, in pixels.</summary>
        public float HeadY { get; }

        /// <summary>Glow shape; see <see cref="AddonStaffStats.TryParseGlowPath"/>. An empty string is the vanilla round glow.</summary>
        public string GlowPath { get; }

        /// <summary>Staff image; null uses the default staff's look.</summary>
        public Func<XX.MImage> LookImage { get; }
    }

    /// <summary>Grenade info, read-only. <see cref="Type"/> is a name from <see cref="AddonGrenadeTypes"/>; see <see cref="AddonGradeValues"/> for how values are written.</summary>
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

        /// <summary>Grenade type: <c>Fire</c>, <c>Stun</c> or <c>Magic</c>.</summary>
        public string Type { get; }

        /// <summary>HP damage, 1 or 2 numbers: one for grade 0 and one for grade 4; with one number every grade is the same.</summary>
        public float[] Damage { get; }

        /// <summary>MP damage, written like <see cref="Damage"/>.</summary>
        public float[] MpDamage { get; }

        /// <summary>Explosion radius in tiles, written like <see cref="Damage"/>; every number is greater than 0.</summary>
        public float[] Radius { get; }

        /// <summary>Color of the aiming arc and blast circle, 0xAARRGGBB; null uses the game's color for the type.</summary>
        public uint? ColorArgb { get; }
    }

    /// <summary>Chest info, read-only. See <see cref="AddonChestPrizes"/> for how the prize table is written.</summary>
    public sealed class ItemChestInfo
    {
        internal ItemChestInfo(bool rare, uint colorArgb, IReadOnlyList<AddonChestPrize> prizes)
        {
            Rare = rare;
            ColorArgb = colorArgb;
            Prizes = prizes;
        }

        /// <summary>Rare chest (the game's is_rare).</summary>
        public bool Rare { get; }

        /// <summary>Chest color, 0xAARRGGBB.</summary>
        public uint ColorArgb { get; }

        /// <summary>Prize table, at least one row; opening picks a random row by <see cref="AddonChestPrize.Weight"/>.</summary>
        public IReadOnlyList<AddonChestPrize> Prizes { get; }
    }

    /// <summary>Food info, read-only. See <see cref="AddonFoodEffects"/> for how effects are written.</summary>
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

        /// <summary>How much it fills the stomach when eaten, 1 to <see cref="AddonFoodEffects.MaxFullness"/>.</summary>
        public int Fullness { get; }

        /// <summary>Effect names and levels of this food, in the order written.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Effects { get; }

        /// <summary>Drunk rather than eaten.</summary>
        public bool Drink { get; }

        /// <summary>Can be eaten in combat; drinks can always be drunk.</summary>
        public bool EdibleInBattle { get; }

        /// <summary>Spoils.</summary>
        public bool Rots { get; }

        /// <summary>Digestion speed multiplier, greater than 0.</summary>
        public float DigestRate { get; }
    }

    /// <summary>Item definition, read-only after construction.</summary>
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

        /// <summary>The item's name: text, or a string key in the form <c>&amp;&amp;key</c>.</summary>
        public string NameKey { get; }

        /// <summary>The item's description: text or a string key.</summary>
        public string DescriptionKey { get; }

        /// <summary>The item's icon, as a numeric string of a vanilla item icon index (an index into <c>MTR.AItemIcon</c>).</summary>
        public string Icon { get; }

        /// <summary>Icon color (see <see cref="AddonColor"/>); an empty string uses the color the game gives by icon.</summary>
        public string Color { get; }

        /// <summary>The item's selling price.</summary>
        public int Price { get; }

        /// <summary>The most items one inventory slot can stack.</summary>
        public int StackLimit { get; }

        /// <summary>The item's category: flag names of the game's <c>NelItem.CATEG</c>.</summary>
        public string Category { get; }

        /// <summary>Use effects; null if there are none.</summary>
        public ItemUseEffect UseEffect { get; }

        /// <summary>Cooking info; null if the item is not an ingredient.</summary>
        public ItemCookingInfo Cooking { get; }

        /// <summary>Item kind; see <see cref="AddonItemKind"/>.</summary>
        public AddonItemKind Kind { get; }

        /// <summary>Staff info; null when <see cref="Kind"/> is not <c>Staff</c>.</summary>
        public ItemStaffInfo Staff { get; }

        /// <summary>Grenade info; null when <see cref="Kind"/> is not <c>Grenade</c>.</summary>
        public ItemGrenadeInfo Grenade { get; }

        /// <summary>Chest info; null when <see cref="Kind"/> is not <c>Chest</c>.</summary>
        public ItemChestInfo Chest { get; }

        /// <summary>Food info; null when <see cref="Kind"/> is not <c>Food</c>.</summary>
        public ItemFoodInfo Food { get; }

        /// <summary>Where the item comes from; always <see cref="ContentOrigin.Addon"/> for custom items.</summary>
        public ContentOrigin Origin => ContentOrigin.Addon;

        /// <summary>The matching vanilla item key; custom items have none, so always null.</summary>
        public string NativeKey => null;

        /// <summary>Whether it is read-only (true for vanilla mirrors); always false for custom items.</summary>
        public bool IsReadOnly => false;

        /// <summary>Whether it is a virtual item, i.e. the game has no such item and it is only a placeholder for a vanilla skill book; always false for custom items.</summary>
        public bool IsVirtual => false;
    }

    /// <summary>Plugin definition, read-only after construction.</summary>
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

        /// <summary>Id of the item it belongs to.</summary>
        public string ItemId { get; }

        /// <summary>The plugin's name: text or a string key.</summary>
        public string TitleKey { get; }

        /// <summary>The plugin's description: text or a string key.</summary>
        public string DescriptionKey { get; }

        /// <summary>Plugin icon: the frame name of a vanilla plugin icon.</summary>
        public string Icon { get; }

        /// <summary>Number of slots it takes when equipped.</summary>
        public int Cost { get; }

        /// <summary>Where the plugin comes from; always <see cref="ContentOrigin.Addon"/> for custom plugins.</summary>
        public ContentOrigin Origin => ContentOrigin.Addon;
        /// <summary>The matching vanilla key; custom plugins have none, so always null.</summary>
        public string NativeKey => null;
        /// <summary>Whether it is read-only (true for vanilla mirrors); always false for custom plugins.</summary>
        public bool IsReadOnly => false;
    }

    /// <summary>Skill definition, read-only after construction.</summary>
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

        /// <summary>Trigger key combination (see <see cref="AddonSkillKeys"/> for the format); an empty string means it cannot be triggered by keys.</summary>
        public string TriggerKey { get; }

        /// <summary>Which tab of the skill menu it is listed under.</summary>
        public AddonSkillTab Tab { get; }

        /// <summary>Id of the item it belongs to.</summary>
        public string ItemId { get; }

        /// <summary>The skill's name: text or a string key.</summary>
        public string TitleKey { get; }

        /// <summary>The skill's description: text or a string key.</summary>
        public string DescriptionKey { get; }

        /// <summary>Icon of the skill book, as a numeric string of a vanilla item icon index.</summary>
        public string Icon { get; }

        /// <summary>When the skill is unlocked; see <see cref="AddonSkillUnlockPolicy"/>.</summary>
        public AddonSkillUnlockPolicy Unlock { get; }

        /// <summary>Where the skill comes from; always <see cref="ContentOrigin.Addon"/> for custom skills.</summary>
        public ContentOrigin Origin => ContentOrigin.Addon;
        /// <summary>The matching vanilla key; custom skills have none, so always null.</summary>
        public string NativeKey => null;
        /// <summary>Whether it is read-only (true for vanilla mirrors); always false for custom skills.</summary>
        public bool IsReadOnly => false;
    }

    /// <summary>Builder for item definitions.</summary>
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

        /// <summary>The item's id.</summary>
        public ItemDefinitionBuilder(string id) => this.id = id;

        /// <summary>Sets the assembly that defines it (the mod's dll).</summary>
        public ItemDefinitionBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        /// <summary>Sets the name, description and icon; see <see cref="ItemDefinition.NameKey"/> and <see cref="ItemDefinition.Icon"/> for the format.</summary>
        public ItemDefinitionBuilder SetPresentation(string nameKey, string descriptionKey, string icon)
        {
            this.nameKey = nameKey ?? string.Empty;
            this.descriptionKey = descriptionKey ?? string.Empty;
            this.icon = icon ?? string.Empty;
            return this;
        }

        /// <summary>Icon color, <c>#RRGGBB</c> or <c>#AARRGGBB</c>; an empty string uses the color the game gives by icon.</summary>
        public ItemDefinitionBuilder SetColor(string value)
        {
            color = value ?? string.Empty;
            return this;
        }

        /// <summary>Sets the price, stack limit and category, matching <see cref="ItemDefinition.Price"/>, <see cref="ItemDefinition.StackLimit"/> and <see cref="ItemDefinition.Category"/>.</summary>
        public ItemDefinitionBuilder SetInventory(int price, int stackLimit, string category)
        {
            this.price = price;
            this.stackLimit = stackLimit;
            this.category = category ?? string.Empty;
            return this;
        }

        /// <summary>
        /// Use effects; see <see cref="ItemUseEffect"/>. A null value means the effect is unused; <paramref name="cure"/> and <paramref name="apply"/> join status names with <c>|</c>,
        /// as described in <see cref="AddonItemEffects"/>. With everything empty there is no use effect.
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
        /// Cooking info; see <see cref="ItemCookingInfo"/>. With <paramref name="type"/> empty it is not an ingredient;
        /// see <see cref="AddonItemEffects.TryParseCookingEffects"/> for how <paramref name="effects"/> is written.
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

        /// <summary>Item kind; defaults to <see cref="AddonItemKind.Item"/>. Staff uses the settings of <see cref="SetStaff"/> and <see cref="SetStaffLook"/>, Grenade those of <see cref="SetGrenade"/>, Chest those of <see cref="SetChest"/>, and Food those of <see cref="SetFood"/>.</summary>
        public ItemDefinitionBuilder SetKind(AddonItemKind value)
        {
            kind = value;
            return this;
        }

        /// <summary>
        /// Staff attributes; see <see cref="AddonStaffStats"/>: <paramref name="stats"/> looks like <c>NearPower=1 1.4;FarPower=1 1.6</c>,
        /// and <paramref name="color"/> is <c>#RRGGBB</c> or <c>#AARRGGBB</c>. Used only when Kind is Staff; validated in Build.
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

        /// <summary>The staff's image; see <see cref="ItemStaffInfo.LookImage"/>. Used only when Kind is Staff.</summary>
        public ItemDefinitionBuilder SetStaffLook(Func<XX.MImage> image)
        {
            staffLook = image;
            return this;
        }

        /// <summary>
        /// Grenade info; see <see cref="ItemGrenadeInfo"/>. <paramref name="type"/> is <c>Fire</c>, <c>Stun</c> or <c>Magic</c>, with null meaning Fire;
        /// null values use the type's defaults (see <see cref="AddonGrenadeTypes"/>); an empty <paramref name="color"/> uses the game's color.
        /// Used only when Kind is Grenade; validated in Build.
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
        /// Chest info; see <see cref="ItemChestInfo"/>. See <see cref="AddonChestPrizes"/> for how <paramref name="prizes"/> is written; at least one row is required.
        /// Used only when Kind is Chest; validated in Build.
        /// </summary>
        public ItemDefinitionBuilder SetChest(bool rare, string color, string prizes)
        {
            chestRare = rare;
            chestColor = color ?? string.Empty;
            chestPrizes = prizes ?? string.Empty;
            return this;
        }

        /// <summary>
        /// Food info; see <see cref="ItemFoodInfo"/>. See <see cref="AddonFoodEffects"/> for how <paramref name="effects"/> is written.
        /// Used only when Kind is Food; validated in Build.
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

        /// <summary>Uses an image from the mod's Res as the icon; see <see cref="AddonDefinition.IconImage"/>.</summary>
        public ItemDefinitionBuilder SetIconImage(Func<XX.MImage> image)
        {
            iconImage = image;
            return this;
        }

        /// <summary>Sets the callback type.</summary>
        public ItemDefinitionBuilder SetBehavior(Type type)
        {
            behaviorType = type;
            return this;
        }

        /// <summary>Validates and builds the item definition.</summary>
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

        /// <summary>Attributes used when SetStaff was never called: every attribute with a default takes it.</summary>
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

    /// <summary>Validation shared by the three definition builders: id, source assembly, and whether the Behavior implements the matching contract.</summary>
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

    /// <summary>Builder for plugin definitions.</summary>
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

        /// <summary>The plugin's id.</summary>
        public PluginDefinitionBuilder(string id) => this.id = id;

        /// <summary>Sets the assembly that defines it (the mod's dll).</summary>
        public PluginDefinitionBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        /// <summary>Sets the id of the item it belongs to; see <see cref="AddonIdentifier"/> for the format.</summary>
        public PluginDefinitionBuilder SetOwnerItem(string value)
        {
            itemId = value ?? string.Empty;
            return this;
        }

        /// <summary>Sets the name, description and icon, in the same form as <see cref="PluginDefinition.TitleKey"/> and <see cref="PluginDefinition.Icon"/>.</summary>
        public PluginDefinitionBuilder SetPresentation(string title, string description, string iconValue)
        {
            titleKey = title ?? string.Empty;
            descriptionKey = description ?? string.Empty;
            icon = iconValue ?? string.Empty;
            return this;
        }

        /// <summary>Sets how many slots it takes when equipped; must be ≥ 0, defaults to 1.</summary>
        public PluginDefinitionBuilder SetCost(int value)
        {
            cost = value;
            return this;
        }

        /// <summary>Uses an image from the mod's Res as the icon; see <see cref="AddonDefinition.IconImage"/>.</summary>
        public PluginDefinitionBuilder SetIconImage(Func<XX.MImage> image)
        {
            iconImage = image;
            return this;
        }

        /// <summary>Sets the callback type, which must implement <see cref="IPluginBehavior"/>.</summary>
        public PluginDefinitionBuilder SetBehavior(Type type)
        {
            behaviorType = type;
            return this;
        }

        /// <summary>Validates and builds the plugin definition.</summary>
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

    /// <summary>Builder for skill definitions.</summary>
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

        /// <summary>The skill's id.</summary>
        public SkillDefinitionBuilder(string id) => this.id = id;

        /// <summary>Sets the assembly that defines it (the mod's dll).</summary>
        public SkillDefinitionBuilder SetProviderAssembly(Assembly assembly)
        {
            providerAssembly = assembly;
            return this;
        }

        /// <summary>Sets the id of the item it belongs to; see <see cref="AddonIdentifier"/> for the format.</summary>
        public SkillDefinitionBuilder SetOwnerItem(string value)
        {
            itemId = value ?? string.Empty;
            return this;
        }

        /// <summary>Sets the name, description and icon, in the same form as <see cref="SkillDefinition.TitleKey"/> and <see cref="SkillDefinition.Icon"/>.</summary>
        public SkillDefinitionBuilder SetPresentation(string title, string description, string iconValue)
        {
            titleKey = title ?? string.Empty;
            descriptionKey = description ?? string.Empty;
            icon = iconValue ?? string.Empty;
            return this;
        }

        /// <summary>Sets when the skill is learned; defaults to <see cref="AddonSkillUnlockPolicy.ConsumeOwnerItem"/>.</summary>
        public SkillDefinitionBuilder SetUnlock(AddonSkillUnlockPolicy value)
        {
            unlock = value;
            return this;
        }

        /// <summary>Which tab of the skill menu it is listed under; defaults to Attack.</summary>
        public SkillDefinitionBuilder SetTab(AddonSkillTab value)
        {
            tab = value;
            return this;
        }

        /// <summary>Triggered by these keys (see <see cref="AddonSkillKeys"/>); the Behavior must implement <see cref="ISkillTriggerBehavior"/>.</summary>
        public SkillDefinitionBuilder SetTriggerKey(string value)
        {
            triggerKey = (value ?? string.Empty).Trim();
            return this;
        }

        /// <summary>Uses an image from the mod's Res as the icon; see <see cref="AddonDefinition.IconImage"/>.</summary>
        public SkillDefinitionBuilder SetIconImage(Func<XX.MImage> image)
        {
            iconImage = image;
            return this;
        }

        /// <summary>Sets the callback type.</summary>
        public SkillDefinitionBuilder SetBehavior(Type type)
        {
            behaviorType = type;
            return this;
        }

        /// <summary>Validates and builds the skill definition.</summary>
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

    /// <summary>Exception thrown when a definition fails validation.</summary>
    public sealed class AddonDefinitionException : Exception
    {
        /// <summary>The message says which definition and which entry is wrong.</summary>
        public AddonDefinitionException(string message) : base(message) { }
    }
}
