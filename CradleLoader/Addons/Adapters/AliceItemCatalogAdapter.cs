using System;
using System.Collections.Generic;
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
            var customKeys = new HashSet<string>(
                catalog.Items.Select(x => AdapterKey.For("item", x.Item.Id))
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

            return true;
        }

        // 延迟到第一次使用物品时创建：此时 SkillManager 和 ENHA 的物品已就绪，Overlay 才能找到挂载的原版技能书和插件物品。
        private ItemExecutionPipeline Pipeline => pipeline ??= new ItemExecutionPipeline(catalog);

        internal bool TryExecuteCustom(string nativeKey, int grade, bool probe, out int nativeResult)
        {
            nativeResult = 0;
            if (!TryGetCustomId(nativeKey, out string itemId))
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
                    string key = AdapterKey.For("item", registration.Item.Id);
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

        private static NelItem CreateNativeItem(string key, ItemDefinition definition)
        {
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
            item.stock = definition.StackLimit;
            item.category = NelItem.calcCateg(definition.Category ?? string.Empty);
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
            item.fineNameLocalized();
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
}
