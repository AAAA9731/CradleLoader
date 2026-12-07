using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using CradleLoader.Addons.Composition;
using CradleLoader.Addons.Definitions;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Catalog
{
    /// <summary>一件自定义物品，以及挂在它上面的插件和技能。</summary>
    public sealed class ItemRegistration
    {
        internal ItemRegistration(
            ItemDefinition item,
            IReadOnlyList<PluginDefinition> plugins,
            IReadOnlyList<SkillDefinition> skills)
        {
            Item = item;
            Plugins = plugins;
            Skills = skills;
        }

        /// <summary>物品定义。</summary>
        public ItemDefinition Item { get; }

        /// <summary>属于这件物品的插件（<see cref="PluginDefinition.ItemId"/> 指向它的）。</summary>
        public IReadOnlyList<PluginDefinition> Plugins { get; }

        /// <summary>属于这件物品的技能（<see cref="SkillDefinition.ItemId"/> 指向它的）。</summary>
        public IReadOnlyList<SkillDefinition> Skills { get; }
    }

    /// <summary>启动时构建的扩展定义目录，构建后不变；原版镜像由 <c>ReplaceNative*</c> 刷新。插件和技能通过 ItemId 挂回物品。</summary>
    public sealed class AddonCatalog
    {
        private readonly IReadOnlyDictionary<string, ItemRegistration> items;
        private readonly IReadOnlyDictionary<string, PluginDefinition> plugins;
        private readonly IReadOnlyDictionary<string, SkillDefinition> skills;
        private readonly IReadOnlyDictionary<string, ItemOverlay> overlays;
        private readonly AddonServiceProvider services;
        private readonly NativeContentMirror native = new NativeContentMirror();

        internal AddonCatalog(
            IReadOnlyDictionary<string, ItemRegistration> items,
            IReadOnlyDictionary<string, PluginDefinition> plugins,
            IReadOnlyDictionary<string, SkillDefinition> skills,
            IReadOnlyDictionary<string, ItemOverlay> overlays,
            AddonServiceProvider services)
        {
            this.items = Freeze(items);
            this.plugins = Freeze(plugins);
            this.skills = Freeze(skills);
            this.overlays = Freeze(overlays);
            this.services = services;
        }

        /// <summary>构建目录；CradleLoader 内部使用，游戏里取目录用 <c>CLAddonsAPI.Catalog</c>。</summary>
        internal static AddonCatalog Discover(IEnumerable<Assembly> assemblies)
        {
            var saved = new AddonSaveData();
            return AddonCatalogBuilder.Discover(
                assemblies ?? Array.Empty<Assembly>(),
                new ModifierEngine(),
                new AddonStateStore(() => saved));
        }

        /// <summary>全部自定义物品。</summary>
        public IReadOnlyCollection<ItemRegistration> Items => items.Values.ToArray();

        /// <summary>全部自定义插件。</summary>
        public IReadOnlyCollection<PluginDefinition> Plugins => plugins.Values.ToArray();

        /// <summary>全部自定义技能。</summary>
        public IReadOnlyCollection<SkillDefinition> Skills => skills.Values.ToArray();

        /// <summary>全部物品覆盖行为，按执行顺序排好（Priority 小的在前）。</summary>
        public IReadOnlyCollection<ItemOverlay> ItemOverlays => InExecutionOrder(overlays.Values);

        /// <summary>原版物品的只读镜像，按 Id 排序。</summary>
        public IReadOnlyCollection<NativeItemDescriptor> NativeItems =>
            native.Items.Values.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();

        /// <summary>自定义和原版的物品（原版为只读镜像），按 Id 排序。</summary>
        public IReadOnlyCollection<IItemDescriptor> AllItems => items.Values
            .Select(x => (IItemDescriptor)x.Item)
            .Concat(native.Items.Values)
            .OrderBy(x => x.Id, StringComparer.Ordinal)
            .ToArray();

        /// <summary>自定义和原版的插件（原版为只读镜像），按 Id 排序。</summary>
        public IReadOnlyCollection<IPluginDescriptor> AllPlugins => plugins.Values
            .Cast<IPluginDescriptor>()
            .Concat(native.Plugins.Values)
            .OrderBy(x => x.Id, StringComparer.Ordinal)
            .ToArray();

        /// <summary>自定义和原版的技能（原版为只读镜像），按 Id 排序。</summary>
        public IReadOnlyCollection<ISkillDescriptor> AllSkills => skills.Values
            .Cast<ISkillDescriptor>()
            .Concat(native.Skills.Values)
            .OrderBy(x => x.Id, StringComparer.Ordinal)
            .ToArray();

        /// <summary>按 id 取自定义物品；没有时返回 null。</summary>
        public ItemRegistration GetItem(string id) =>
            id != null && items.TryGetValue(id, out ItemRegistration value) ? value : null;

        /// <summary>按 id 取自定义插件；没有时返回 null。</summary>
        public PluginDefinition GetPlugin(string id) =>
            id != null && plugins.TryGetValue(id, out PluginDefinition value) ? value : null;

        /// <summary>按 id 取自定义技能；没有时返回 null。</summary>
        public SkillDefinition GetSkill(string id) =>
            id != null && skills.TryGetValue(id, out SkillDefinition value) ? value : null;

        /// <summary>按 id 取物品，自定义和原版都查；没有时返回 null。</summary>
        public IItemDescriptor GetItemDescriptor(string id)
        {
            ItemRegistration addon = GetItem(id);
            if (addon != null)
            {
                return addon.Item;
            }

            return id != null && native.Items.TryGetValue(id, out NativeItemDescriptor descriptor)
                ? descriptor
                : null;
        }

        /// <summary>取指向 <paramref name="targetItemId"/> 的全部覆盖，按执行顺序排好。</summary>
        public IReadOnlyList<ItemOverlay> GetItemOverlays(string targetItemId) => InExecutionOrder(
            overlays.Values.Where(x => string.Equals(x.TargetItemId, targetItemId, StringComparison.Ordinal)));

        internal object CreateBehavior(AddonDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            return CreateBehavior(definition.BehaviorType);
        }

        internal object CreateBehavior(Type behaviorType) =>
            behaviorType == null ? null : services.Create(behaviorType);

        internal void ReplaceNativeItems(IEnumerable<NativeItemDescriptor> descriptors)
        {
            var replacement = new Dictionary<string, NativeItemDescriptor>(StringComparer.Ordinal);
            foreach (NativeItemDescriptor descriptor in descriptors ?? Array.Empty<NativeItemDescriptor>())
            {
                if (descriptor == null)
                {
                    continue;
                }

                if (items.ContainsKey(descriptor.Id))
                {
                    throw new AddonDefinitionException(
                        "Native item id '" + descriptor.Id + "' conflicts with an Addons item.");
                }

                if (replacement.ContainsKey(descriptor.Id))
                {
                    throw new AddonDefinitionException(
                        "Native item id '" + descriptor.Id + "' is projected more than once.");
                }

                replacement.Add(descriptor.Id, descriptor);
            }

            native.ReplaceItems(replacement);
        }

        internal void ReplaceNativePlugins(IEnumerable<NativePluginDescriptor> descriptors) =>
            native.ReplacePlugins(descriptors);

        internal void ReplaceNativeSkills(IEnumerable<NativeSkillDescriptor> descriptors) =>
            native.ReplaceSkills(descriptors);

        private static ItemOverlay[] InExecutionOrder(IEnumerable<ItemOverlay> candidates) => candidates
            .OrderBy(x => x.Priority)
            .ThenBy(x => x.Id, StringComparer.Ordinal)
            .ToArray();

        private static IReadOnlyDictionary<string, TValue> Freeze<TValue>(
            IEnumerable<KeyValuePair<string, TValue>> source) =>
            new ReadOnlyDictionary<string, TValue>(
                new Dictionary<string, TValue>(source, StringComparer.Ordinal));
    }
}
