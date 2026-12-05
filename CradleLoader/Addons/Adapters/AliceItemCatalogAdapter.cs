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
    /// <summary>物品目录适配：把 Addons 物品投影成原版 NelItem，并执行自定义物品的使用。</summary>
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

            // 扩展物品、插件物品和技能书占用的 key 不进原版镜像，否则同一物品既是扩展内容又是原版内容。
            // 宝箱的图鉴条目和食物的隐藏物品也由安装建出（见 CreateNativeItem、AliceFoodAdapter.Register），一并排除。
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

            // 原版 key → Addons id：先放镜像出的原版物品，再用安装成功的扩展物品覆盖。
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

            // 宝箱的奖品可能是插件或技能书，它们在 InstallEnhancers、InstallSkills 之后才有物品。这里先填已有的，其余由 AddonRuntime 在那之后调 Refresh 补上。
            AliceChestAdapter.Refresh();
            return true;
        }

        // 延迟到第一次使用物品时创建：此时 SkillManager 和 ENHA 的物品已就绪，Overlay 才能找到挂载的原版技能书和插件物品。
        private ItemExecutionPipeline Pipeline => pipeline ??= new ItemExecutionPipeline(catalog);

        internal bool TryExecuteCustom(string nativeKey, int grade, bool probe, out int nativeResult)
        {
            nativeResult = 0;
            // 用原版 Use 执行的物品不在这里处理，见 BeginCustomVanillaUse。
            if (!TryGetCustomId(nativeKey, out string itemId) || UsesGameUse(itemId))
            {
                return false;
            }

            // 探测只回答能不能用：没有 OnUse 的物品用不了；探测时既不执行也不通知。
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

        /// <summary>用原版 Use 执行的扩展物品：记下这次使用，原版 NelItem.Use 照常执行；其它物品返回 null。</summary>
        internal CustomVanillaUse BeginCustomVanillaUse(string nativeKey, int grade)
        {
            if (!TryGetCustomId(nativeKey, out string itemId) || !UsesGameUse(itemId))
            {
                return null;
            }

            // Overlay 包住原版效果：BeforeUse 在原版 Use 之前，AfterUse 在 CompleteCustomVanillaUse 里。
            return new CustomVanillaUse(itemId, grade, Pipeline.BeginNative(itemId, grade, ContentOrigin.Addon));
        }

        /// <summary>原版 Use 返回非零后执行 OnUse（如有）并通知拥有者；返回 0 时不跑 OnUse 也不通知，Overlay 的 AfterUse 仍收到 Rejected。</summary>
        internal void CompleteCustomVanillaUse(CustomVanillaUse use, int nativeResult)
        {
            if (use == null)
            {
                return;
            }

            // 原版效果生效后再跑 OnUse（它的结果不影响这次使用），最后才是 Overlay 的 AfterUse。
            // 手雷的行为是 IGrenadeBehavior，爆炸时由 AliceGrenadeAdapter 调用，这里不跑。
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

        /// <summary>把游戏目录里的原版物品抓成只读快照；单个物品投影失败不影响其余物品。</summary>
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

        /// <summary>把扩展物品投影成原版 NelItem；返回安装成功的 原版 key → Addons id。</summary>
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

        // 用原版 NelItem.Use 执行的物品：有 UseEffect，或是手雷（原版炸弹分支投掷）。
        private bool UsesGameUse(string itemId)
        {
            ItemDefinition item = catalog.GetItem(itemId)?.Item;
            return item != null && (item.UseEffect != null || item.Kind == AddonItemKind.Grenade);
        }

        /// <summary>扩展物品的全部使用数值，每个效果一个，顺序同原版 NelItem.Use；没有 UseEffect 时返回 false。返回的数组不要修改。</summary>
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

        /// <summary>宝箱的 key 前缀，原版 <c>ReelManager.GetIR(NelItem)</c> 用它切出容器的 key。</summary>
        internal const string ChestKeyPrefix = "itemreelC_";

        /// <summary>宝箱的图鉴条目 key 前缀；图鉴条目不进 Addons 目录。</summary>
        internal const string FieldGuideKeyPrefix = "itemreelG_";

        /// <summary>Addons 物品的基础 key（不带宝箱前缀）；宝箱的容器在 <c>ReelManager.OItemR</c> 里也用这个 key。</summary>
        internal static string BaseKeyOf(ItemDefinition definition) => AdapterKey.For("item", definition.Id);

        /// <summary>物品在原版里的 key：宝箱是 itemreelC_ 加基础 key，其它物品就是基础 key。</summary>
        internal static string NativeKeyOf(ItemDefinition definition) =>
            definition.Kind == AddonItemKind.Chest ? ChestKeyPrefix + BaseKeyOf(definition) : BaseKeyOf(definition);

        /// <summary>Addons 的物品、插件或技能 id 对应的原版物品 key（插件是插件物品，技能是技能书）；不是 Addons id 时为 null。</summary>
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
                // 图鉴条目和宝箱都用原版的 CreateReelItemEntry 建。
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

        // 宝箱的分类、名字、说明、详情、颜色和图标沿用原版 CreateReelItemEntry 的设定，不覆盖；奖品和颜色组由 AliceChestAdapter 登记。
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
                // 普通物品去掉这些位：使用效果会自己加回 CURE_*、SER_*；FOOD 没有料理时吃东西的菜单会崩溃；BOMB、BOTTLE 属于手雷和容器。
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

            // NelItem.getColor 在 SpecificColor.a > 0 时用它染色（原版图标是单色剪影），否则按图标编号查表。
            // Res 里的图自带颜色，没填颜色时用白色原样显示。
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
            // 法杖、手雷和食物没有使用效果和料理，传 null 清掉该物品上残留的使用数值和料理信息；食物的料理由 AliceFoodAdapter 登记。
            bool noUseData = definition.Kind != AddonItemKind.Item;
            ConfigureUseEffect(item, noUseData ? null : definition.UseEffect, definition.Id);
            ConfigureCooking(item, noUseData ? null : definition.Cooking, definition.Id);
            if (staff)
            {
                // 杖固定为原版杖的分类和详情，数值由 AliceStaffAdapter 登记。
                item.category = NelItem.CATEG.ANC | NelItem.CATEG.TOOL;
                item.FnGetDetail = NelItem.fnGetDetailCane;
                AliceStaffAdapter.Register(item, definition);
                AliceGrenadeAdapter.Unregister(item.key);
                AliceChestAdapter.Unregister(item.key);
                AliceFoodAdapter.Unregister(item.key);
            }
            else if (grenade)
            {
                // 手雷是原版炸弹（BOMB 分类），使用时走 NelItem.Use 的投掷分支；数值和颜色由 AliceGrenadeAdapter 登记。
                item.category = NelItem.CATEG.BOMB;
#if AIC_030_OR_GREATER
                // 0.29 没有 fnGetDetailBomb，那里的炸弹用默认详情。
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
        /// 按原版 NelItem.Use 的顺序写入 category、value、value2、value3 和 max_grade_enpower，完整数值列表存入 useNumbers。
        /// use 为 null 时清掉这些值和 Oser_cure、Oser_apply，max_grade_enpower 回到原版默认的 3。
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

            // 原版按 HP、MP_CRACK、MP、EP、SER_CURE、SER_APPLY 的顺序，每个存在的效果取下一个数值。
            // CURE_EP 的数值是减少量，所以取反。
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

            // 原版字段只放前三个，没有的保持 0。
            item.value = numbers.Length > 0 ? numbers[0] : 0f;
            item.value2 = numbers.Length > 1 ? numbers[1] : 0f;
            item.value3 = numbers.Length > 2 ? numbers[2] : 0f;
            item.max_grade_enpower = use.GradeMultiplier;
        }

        // 位移用 1UL，与 M2Ser 读位时的 1L << ser 一致；原版表解析用 int 移位，SER 值 32 以上会错位。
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

        /// <summary>按原版 RECIPEINFO 行写入料理信息（类别、fullness、效果值、效果名）；没有 Cooking 时清掉。</summary>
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
            // 文案系统未就绪时退回原版 key 作名字；每次 TryInstall 都会重新投影。
            string name = AdapterSafe.Read(() => item.getLocalizedName(0) ?? key, key);

            // 部分原版描述要求场景或存档已就绪，失败时描述留空，其余元数据照常镜像。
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

    /// <summary>一次原版 Use 的记录：执行前记下物品和等级，执行后交给 CompleteCustomVanillaUse。</summary>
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

        /// <summary>挂在这个物品上的 Overlay；没有时为 null。</summary>
        internal NativeItemUseInvocation Overlays { get; }
    }
}
