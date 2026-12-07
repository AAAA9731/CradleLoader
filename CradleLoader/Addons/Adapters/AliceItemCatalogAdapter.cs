using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using nel;
using CradleLoader.Addons.Authoring;
using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Definitions;
using CradleLoader.Addons.Runtime;
using XX;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>Item catalog adapter: projects Addons items into vanilla NelItems and runs the use of custom items.</summary>
    internal sealed class AliceItemCatalogAdapter
    {
        private static readonly Dictionary<string, float[]> useNumbers = new Dictionary<string, float[]>(StringComparer.Ordinal);

        private readonly AddonCatalog catalog;
        private readonly object gate = new object();
        private ItemExecutionPipeline pipeline;
        private IReadOnlyDictionary<string, string> customIdsByKey = EmptyMap();
        private IReadOnlyDictionary<string, string> itemIdsByKey = EmptyMap();

        internal AliceItemCatalogAdapter(AddonCatalog catalog)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        internal bool TryInstall()
        {
            if (!NelItem.preparedData())
            {
                return false;
            }

            // Keys taken by extended items, plugin items and skill books stay out of the vanilla mirror; otherwise one item would be both extension and vanilla content.
            // Chest guide entries and the hidden items of food are also built by installation (see CreateNativeItem, AliceFoodAdapter.Register) and are excluded too.
            var customKeys = new HashSet<string>(
                catalog.Items.Select(x => NativeKeyOf(x.Item))
                    .Concat(catalog.Items.Where(x => x.Item.Kind == AddonItemKind.Chest).Select(x => FieldGuideKeyPrefix + BaseKeyOf(x.Item)))
                    .Concat(catalog.Items.Where(x => x.Item.Kind == AddonItemKind.Food).Select(x => AliceFoodAdapter.HiddenKeyOf(NativeKeyOf(x.Item))))
                    .Concat(catalog.Plugins.Select(x => ENHA.enhancer_item_header + AdapterKey.For("plugin", x.Id)))
                    .Concat(catalog.Skills.Select(x => SkillManager.skillbook_item_header + AdapterKey.For("skill", x.Id))),
                StringComparer.Ordinal);

            List<NativeItemDescriptor> projected = ProjectNativeItems(customKeys);
            Dictionary<string, string> installedCustomIds = InstallCustomItems();

            catalog.ReplaceNativeItems(projected);
            pipeline?.Dispose();
            pipeline = null;

            // Vanilla key → Addons id: mirrored vanilla items go in first, then successfully installed extended items overwrite them.
            var idsByKey = projected.ToDictionary(x => x.NativeKey, x => x.Id, StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> custom in installedCustomIds)
            {
                idsByKey[custom.Key] = custom.Value;
            }

            lock (gate)
            {
                customIdsByKey = installedCustomIds;
                itemIdsByKey = idsByKey;
            }

            // Chest prizes may be plugins or skill books, which only have items after InstallEnhancers and InstallSkills. Fill what exists now; AddonRuntime calls Refresh afterwards for the rest.
            AliceChestAdapter.Refresh();
            return true;
        }

        // Created lazily on the first item use: by then SkillManager and ENHA items are ready, so the Overlay can find the vanilla skill books and plugin items it attaches to.
        private ItemExecutionPipeline Pipeline => pipeline ??= new ItemExecutionPipeline(catalog);

        internal bool TryExecuteCustom(string nativeKey, int grade, bool probe, out int nativeResult)
        {
            nativeResult = 0;
            // Items run through vanilla Use are not handled here; see BeginCustomVanillaUse.
            if (!TryGetCustomId(nativeKey, out string itemId) || UsesGameUse(itemId))
            {
                return false;
            }

            // A probe only answers whether it can be used: items without OnUse cannot; probes neither run nor notify.
            if (probe)
            {
                nativeResult = catalog.GetItem(itemId)?.Item.BehaviorType != null ? 1 : 0;
                return true;
            }

            ItemUseResult result = Pipeline.ExecuteCustom(itemId, grade);
            AddonRuntime.NotifyOwnerItemUsed(itemId, result);
            nativeResult = result == ItemUseResult.Succeeded ? 1 : 0;
            return true;
        }

        internal NativeItemUseInvocation BeginNative(string nativeKey, int grade)
        {
            if (!TryGetItemId(nativeKey, out string itemId) || TryGetCustomId(nativeKey, out _))
            {
                return null;
            }

            return Pipeline.BeginNative(itemId, grade);
        }

        internal void CompleteNative(NativeItemUseInvocation invocation, int nativeResult) =>
            pipeline?.CompleteNative(invocation, nativeResult);

        /// <summary>Extended items run through vanilla Use: records this use and lets the game's NelItem.Use run as usual; returns null for other items.</summary>
        internal CustomVanillaUse BeginCustomVanillaUse(string nativeKey, int grade)
        {
            if (!TryGetCustomId(nativeKey, out string itemId) || !UsesGameUse(itemId))
            {
                return null;
            }

            // The Overlay wraps the vanilla effect: BeforeUse before the vanilla Use, AfterUse in CompleteCustomVanillaUse.
            return new CustomVanillaUse(itemId, grade, Pipeline.BeginNative(itemId, grade, ContentOrigin.Addon));
        }

        /// <summary>After vanilla Use returns non-zero, runs OnUse (if any) and notifies the owner; on 0 neither OnUse nor notification runs, but the Overlay's AfterUse still receives Rejected.</summary>
        internal void CompleteCustomVanillaUse(CustomVanillaUse use, int nativeResult)
        {
            if (use == null)
            {
                return;
            }

            // OnUse runs after the vanilla effect applies (its result does not affect this use), and the Overlay's AfterUse comes last.
            // A grenade's behavior is an IGrenadeBehavior, called by AliceGrenadeAdapter on explosion, so it does not run here.
            ItemDefinition item = catalog.GetItem(use.ItemId)?.Item;
            if (nativeResult > 0 && item?.BehaviorType != null && item.Kind == AddonItemKind.Item)
            {
                Pipeline.RunBehavior(use.ItemId, use.Grade);
            }

            pipeline?.CompleteNative(use.Overlays, nativeResult);
            if (nativeResult > 0)
            {
                AddonRuntime.NotifyOwnerItemUsed(use.ItemId, ItemUseResult.Succeeded);
            }
        }

        internal bool IsCustom(string nativeKey) => TryGetCustomId(nativeKey, out _);

        internal bool TryResolveCustomId(string nativeKey, out string itemId) =>
            TryGetCustomId(nativeKey, out itemId);

        /// <summary>Captures the vanilla items in the game catalog as read-only snapshots; a failing item projection does not affect the others.</summary>
        private List<NativeItemDescriptor> ProjectNativeItems(HashSet<string> customKeys)
        {
            var projected = new List<NativeItemDescriptor>();
            foreach (KeyValuePair<string, NelItem> entry in NelItem.getWholeDictionary().ToArray())
            {
                if (entry.Value == null || customKeys.Contains(entry.Key))
                {
                    continue;
                }

                try
                {
                    projected.Add(ToDescriptor(NativeItemId.FromKey(entry.Key), entry.Key, entry.Value));
                }
                catch (Exception ex)
                {
                    AddonDiagnostics.Report(ex, "projecting native item " + entry.Key);
                }
            }

            return projected;
        }

        /// <summary>Projects extended items into vanilla NelItems; returns vanilla key → Addons id for the ones installed.</summary>
        private Dictionary<string, string> InstallCustomItems()
        {
            var installed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (ItemRegistration registration in catalog.Items.OrderBy(x => x.Item.Id, StringComparer.Ordinal))
            {
                try
                {
                    string key = NativeKeyOf(registration.Item);
                    NelItem native = NelItem.GetById(key, true);
                    if (native == null)
                    {
                        native = CreateNativeItem(key, registration.Item);
                    }
                    else if (native.id != ushort.MaxValue)
                    {
                        throw new InvalidOperationException(
                            "Generated key '" + key + "' is already owned by native item id " + native.id + ".");
                    }

                    ConfigureNativeItem(native, registration.Item);
                    installed.Add(key, registration.Item.Id);
                }
                catch (Exception ex)
                {
                    AddonDiagnostics.Report(ex, "installing Addons item " + registration.Item.Id);
                }
            }

            return installed;
        }

        // Items run through the game's NelItem.Use: they have a UseEffect, or are grenades (thrown through the vanilla bomb branch).
        private bool UsesGameUse(string itemId)
        {
            ItemDefinition item = catalog.GetItem(itemId)?.Item;
            return item != null && (item.UseEffect != null || item.Kind == AddonItemKind.Grenade);
        }

        /// <summary>All use values of an extended item, one per effect, in vanilla NelItem.Use order; returns false without a UseEffect. Do not modify the returned array.</summary>
        internal static bool TryGetUseNumbers(string nativeKey, out float[] numbers)
        {
            numbers = null;
            return nativeKey != null && useNumbers.TryGetValue(nativeKey, out numbers);
        }

        private bool TryGetCustomId(string key, out string id)
        {
            id = null;
            lock (gate)
            {
                return key != null && customIdsByKey.TryGetValue(key, out id);
            }
        }

        private bool TryGetItemId(string key, out string id)
        {
            id = null;
            lock (gate)
            {
                return key != null && itemIdsByKey.TryGetValue(key, out id);
            }
        }

        /// <summary>Key prefix of chests; the game's <c>ReelManager.GetIR(NelItem)</c> cuts the container key from it.</summary>
        internal const string ChestKeyPrefix = "itemreelC_";

        /// <summary>Key prefix of chest guide entries; guide entries do not go into the Addons catalog.</summary>
        internal const string FieldGuideKeyPrefix = "itemreelG_";

        /// <summary>Base key of an Addons item (without the chest prefix); a chest's container in <c>ReelManager.OItemR</c> uses this key too.</summary>
        internal static string BaseKeyOf(ItemDefinition definition) => AdapterKey.For("item", definition.Id);

        /// <summary>The item's key in the game: itemreelC_ plus the base key for chests, the base key for other items.</summary>
        internal static string NativeKeyOf(ItemDefinition definition) =>
            definition.Kind == AddonItemKind.Chest ? ChestKeyPrefix + BaseKeyOf(definition) : BaseKeyOf(definition);

        /// <summary>Vanilla item key for an Addons item, plugin or skill id (the plugin item for plugins, the skill book for skills); null if it is not an Addons id.</summary>
        internal static string NativeKeyOfAddonId(AddonCatalog catalog, string id)
        {
            if (catalog == null)
            {
                return null;
            }

            ItemRegistration registration = catalog.GetItem(id);
            if (registration != null)
            {
                return NativeKeyOf(registration.Item);
            }

            if (catalog.GetPlugin(id) != null)
            {
                return ENHA.enhancer_item_header + AdapterKey.For("plugin", id);
            }

            if (catalog.GetSkill(id) != null)
            {
                return SkillManager.skillbook_item_header + AdapterKey.For("skill", id);
            }

            return null;
        }

        private static NelItem CreateNativeItem(string key, ItemDefinition definition)
        {
            if (definition.Kind == AddonItemKind.Chest)
            {
                // Guide entries and chests are both built with the game's CreateReelItemEntry.
                ReelManager.CreateReelItemEntry(FieldGuideKeyPrefix + BaseKeyOf(definition), ushort.MaxValue);
                NelItem chest = ReelManager.CreateReelItemEntry(key, ushort.MaxValue);
                if (chest == null)
                {
                    throw new InvalidOperationException("ReelManager rejected Addons chest key '" + key + "'.");
                }

                return chest;
            }

            var item = new NelItem(key, 0, definition.Price, definition.StackLimit);
            NelItem installed = NelItem.CreateItemEntry(key, item, ushort.MaxValue);
            if (installed == null)
            {
                throw new InvalidOperationException("NelItem rejected Addons key '" + key + "'.");
            }

            return installed;
        }

        private static void ConfigureNativeItem(NelItem item, ItemDefinition definition)
        {
            item.price = definition.Price;
            if (definition.Kind == AddonItemKind.Chest)
            {
                ConfigureChest(item, definition);
            }
            else
            {
                ConfigureItem(item, definition);
            }

            item.fineNameLocalized();
        }

        // A chest's category, name, description, detail, colors and icon keep what the game's CreateReelItemEntry sets and are not overwritten; prizes and the color group are registered by AliceChestAdapter.
        private static void ConfigureChest(NelItem item, ItemDefinition definition)
        {
            item.stock = 1;
            ConfigureUseEffect(item, null, definition.Id);
            ConfigureCooking(item, null, definition.Id);
            AliceChestAdapter.Register(item, definition);
            AliceStaffAdapter.Unregister(item.key);
            AliceGrenadeAdapter.Unregister(item.key);
            AliceFoodAdapter.Unregister(item.key);
        }

        private static void ConfigureItem(NelItem item, ItemDefinition definition)
        {
            item.stock = definition.StackLimit;
            item.category = NelItem.calcCateg(definition.Category ?? string.Empty);
            if (definition.Kind == AddonItemKind.Item)
            {
                // Regular items drop these bits: use effects add CURE_* and SER_* back themselves; FOOD without a dish crashes the eating menu; BOMB and BOTTLE belong to grenades and containers.
                item.category &= ~(NelItem.CATEG.CURE_HP | NelItem.CATEG.CURE_MP | NelItem.CATEG.CURE_EP | NelItem.CATEG.CURE_MP_CRACK
                    | NelItem.CATEG.SER_APPLY | NelItem.CATEG.SER_CURE | NelItem.CATEG.BOMB | NelItem.CATEG.BOTTLE | NelItem.CATEG.FOOD);
            }

            bool customIcon = AliceIconAtlas.TryItemIcon("item:" + definition.Id, definition.IconImage, out int customIndex);
            if (customIcon)
            {
                item.specific_icon_id = customIndex;
            }
            else if (int.TryParse(definition.Icon, out int iconId))
            {
                item.specific_icon_id = iconId;
            }

            // NelItem.getColor tints with SpecificColor when its a > 0 (vanilla icons are single-color silhouettes); otherwise it looks up a table by icon index.
            // Res images carry their own colors, so without a set color they show as is in white.
            item.SpecificColor = AddonColor.TryParse(definition.Color, out uint argb)
                ? C32.d2c(argb)
                : customIcon ? new UnityEngine.Color32(255, 255, 255, 255) : default(UnityEngine.Color32);

            item.FnGetName = (builder, _, __) =>
                builder.Set(AdapterText.Resolve(definition.NameKey, definition.Id));
            item.FnGetDesc = (builder, _, __) =>
                builder.Set(AdapterText.Resolve(definition.DescriptionKey, string.Empty));
            bool staff = definition.Kind == AddonItemKind.Staff;
            bool grenade = definition.Kind == AddonItemKind.Grenade;
            bool food = definition.Kind == AddonItemKind.Food;
            // Staves, grenades and food have no use effects or dishes; passing null clears leftover use values and dish info on the item. Food dishes are registered by AliceFoodAdapter.
            bool noUseData = definition.Kind != AddonItemKind.Item;
            ConfigureUseEffect(item, noUseData ? null : definition.UseEffect, definition.Id);
            ConfigureCooking(item, noUseData ? null : definition.Cooking, definition.Id);
            if (staff)
            {
                // Staves always use the vanilla staff category and detail; values are registered by AliceStaffAdapter.
                item.category = NelItem.CATEG.ANC | NelItem.CATEG.TOOL;
                item.FnGetDetail = NelItem.fnGetDetailCane;
                AliceStaffAdapter.Register(item, definition);
                AliceGrenadeAdapter.Unregister(item.key);
                AliceChestAdapter.Unregister(item.key);
                AliceFoodAdapter.Unregister(item.key);
            }
            else if (grenade)
            {
                // Grenades are vanilla bombs (BOMB category) and go through the throwing branch of NelItem.Use; values and colors are registered by AliceGrenadeAdapter.
                item.category = NelItem.CATEG.BOMB;
#if AIC_030_OR_GREATER
                // 0.29 has no fnGetDetailBomb; bombs there use the default detail.
                item.FnGetDetail = NelItem.fnGetDetailBomb;
#endif
                AliceGrenadeAdapter.Register(item, definition);
                AliceStaffAdapter.Unregister(item.key);
                AliceChestAdapter.Unregister(item.key);
                AliceFoodAdapter.Unregister(item.key);
            }
            else if (food)
            {
                AliceFoodAdapter.Register(item, definition);
                AliceStaffAdapter.Unregister(item.key);
                AliceGrenadeAdapter.Unregister(item.key);
                AliceChestAdapter.Unregister(item.key);
            }
            else
            {
                if (item.FnGetDetail == NelItem.fnGetDetailCane)
                {
                    item.FnGetDetail = null;
                }

#if AIC_030_OR_GREATER
                if (item.FnGetDetail == NelItem.fnGetDetailBomb)
                {
                    item.FnGetDetail = null;
                }
#endif

                AliceStaffAdapter.Unregister(item.key);
                AliceGrenadeAdapter.Unregister(item.key);
                AliceChestAdapter.Unregister(item.key);
                AliceFoodAdapter.Unregister(item.key);
            }
        }

        /// <summary>
        /// Writes category, value, value2, value3 and max_grade_enpower in the order of the game's NelItem.Use, and stores the full value list in useNumbers.
        /// With use null, clears these values and Oser_cure, Oser_apply; max_grade_enpower goes back to the vanilla default 3.
        /// </summary>
        private static void ConfigureUseEffect(NelItem item, ItemUseEffect use, string itemId)
        {
            if (use == null)
            {
                NelItem.Oser_cure.Remove(item.key);
                NelItem.Oser_apply.Remove(item.key);
                useNumbers.Remove(item.key);
                item.value = item.value2 = item.value3 = 0f;
                item.max_grade_enpower = AddonItemEffects.DefaultGradeMultiplier;
                return;
            }

            ulong cure = StatusBits(use.Cure, itemId);
            ulong apply = StatusBits(use.Apply, itemId);

            // The game goes in the order HP, MP_CRACK, MP, EP, SER_CURE, SER_APPLY, taking the next value for each effect present.
            // The CURE_EP value is a decrease, so it is negated.
            var effects = new List<(NelItem.CATEG Categ, float Number)>();
            if (use.Hp is int hp)
            {
                effects.Add((NelItem.CATEG.CURE_HP, hp));
            }

            if (use.MpCrack is int mpCrack)
            {
                effects.Add((NelItem.CATEG.CURE_MP_CRACK, mpCrack));
            }

            if (use.Mp is int mp)
            {
                effects.Add((NelItem.CATEG.CURE_MP, mp));
            }

            if (use.Ep is int ep)
            {
                effects.Add((NelItem.CATEG.CURE_EP, -ep));
            }

            if (cure != 0UL)
            {
                effects.Add((NelItem.CATEG.SER_CURE, 0));
            }

            if (apply != 0UL)
            {
                effects.Add((NelItem.CATEG.SER_APPLY, use.ApplyLevel));
            }

            if (effects.Any(x => x.Categ == NelItem.CATEG.SER_CURE))
            {
                NelItem.Oser_cure[item.key] = cure;
            }
            else
            {
                NelItem.Oser_cure.Remove(item.key);
            }

            if (effects.Any(x => x.Categ == NelItem.CATEG.SER_APPLY))
            {
                NelItem.Oser_apply[item.key] = apply;
            }
            else
            {
                NelItem.Oser_apply.Remove(item.key);
            }

            var numbers = new float[effects.Count];
            for (int i = 0; i < effects.Count; i++)
            {
                item.category |= effects[i].Categ;
                numbers[i] = effects[i].Number;
            }

            useNumbers[item.key] = numbers;

            // Vanilla fields hold only the first three; missing ones stay 0.
            item.value = numbers.Length > 0 ? numbers[0] : 0f;
            item.value2 = numbers.Length > 1 ? numbers[1] : 0f;
            item.value3 = numbers.Length > 2 ? numbers[2] : 0f;
            item.max_grade_enpower = use.GradeMultiplier;
        }

        // Shift with 1UL to match 1L << ser when M2Ser reads bits; the game's table parser shifts an int, which misplaces SER values of 32 and up.
        private static ulong StatusBits(IReadOnlyList<string> names, string itemId)
        {
            ulong bits = 0UL;
            foreach (string name in names ?? Array.Empty<string>())
            {
                if (Enum.TryParse<m2d.SER>(name, true, out m2d.SER ser))
                {
                    bits |= 1UL << (int)ser;
                }
                else
                {
                    AddonDiagnostics.Report(
                        new InvalidOperationException("Status '" + name + "' is not a known SER value."),
                        "reading statuses of Addons item " + itemId);
                }
            }

            return bits;
        }

        /// <summary>Writes dish info per the game's RECIPEINFO row (category, fullness, effect values, effect names); clears it without Cooking.</summary>
        private static void ConfigureCooking(NelItem item, ItemCookingInfo cooking, string itemId)
        {
            if (cooking == null)
            {
                item.RecipeInfo = null;
                return;
            }

            string powers = string.Join("|", cooking.Effects.Select(x => x.Value.ToString(CultureInfo.InvariantCulture)));
            string effects = string.Join("|", cooking.Effects.Select(x => x.Key));
            var info = new RCP.RecipeItemInfo(item, cooking.Type, cooking.Fullness, powers, effects);
            if (info.categ == 0)
            {
                item.RecipeInfo = null;
                AddonDiagnostics.Report(
                    new InvalidOperationException("Cooking type '" + cooking.Type + "' is not a known RPI_CATEG."),
                    "installing cooking info of Addons item " + itemId);
                return;
            }

            item.RecipeInfo = info;
        }

        private static NativeItemDescriptor ToDescriptor(string id, string key, NelItem item)
        {
            // When the text system is not ready, falls back to the vanilla key as the name; every TryInstall projects again.
            string name = AdapterSafe.Read(() => item.getLocalizedName(0) ?? key, key);

            // Some vanilla descriptions need the scene or a save to be ready; on failure the description stays empty and the rest of the metadata is mirrored as usual.
            string description = AdapterSafe.Read(
                () =>
                {
                    using (STB builder = TX.PopBld())
                    {
                        item.getDescLocalized(builder, null, 0);
                        return builder.ToString();
                    }
                },
                string.Empty);

            return new NativeItemDescriptor(
                id,
                key,
                name,
                description,
                item.specific_icon_id.ToString(),
                item.price,
                item.stock,
                item.category.ToString());
        }

        private static IReadOnlyDictionary<string, string> EmptyMap() =>
            new Dictionary<string, string>(StringComparer.Ordinal);
    }

    /// <summary>Record of one vanilla Use: the item and grade are recorded before it runs and handed to CompleteCustomVanillaUse after.</summary>
    internal sealed class CustomVanillaUse
    {
        internal CustomVanillaUse(string itemId, int grade, NativeItemUseInvocation overlays)
        {
            ItemId = itemId;
            Grade = grade;
            Overlays = overlays;
        }

        internal string ItemId { get; }

        internal int Grade { get; }

        /// <summary>The Overlay attached to this item; null if none.</summary>
        internal NativeItemUseInvocation Overlays { get; }
    }
}
