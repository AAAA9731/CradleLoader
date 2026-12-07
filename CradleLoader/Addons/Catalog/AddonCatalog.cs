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
    /// <summary>A custom item, with the plugins and skills attached to it.</summary>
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

        /// <summary>The item definition.</summary>
        public ItemDefinition Item { get; }

        /// <summary>Plugins belonging to this item (whose <see cref="PluginDefinition.ItemId"/> points to it).</summary>
        public IReadOnlyList<PluginDefinition> Plugins { get; }

        /// <summary>Skills belonging to this item (whose <see cref="SkillDefinition.ItemId"/> points to it).</summary>
        public IReadOnlyList<SkillDefinition> Skills { get; }
    }

    /// <summary>Catalog of extension definitions built at startup and unchanged afterwards; the vanilla mirrors are refreshed by <c>ReplaceNative*</c>. Plugins and skills attach to items through ItemId.</summary>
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

        /// <summary>Builds the catalog; internal to CradleLoader. In the game, get the catalog from <c>CLAddonsAPI.Catalog</c>.</summary>
        internal static AddonCatalog Discover(IEnumerable<Assembly> assemblies)
        {
            var saved = new AddonSaveData();
            return AddonCatalogBuilder.Discover(
                assemblies ?? Array.Empty<Assembly>(),
                new ModifierEngine(),
                new AddonStateStore(() => saved));
        }

        /// <summary>All custom items.</summary>
        public IReadOnlyCollection<ItemRegistration> Items => items.Values.ToArray();

        /// <summary>All custom plugins.</summary>
        public IReadOnlyCollection<PluginDefinition> Plugins => plugins.Values.ToArray();

        /// <summary>All custom skills.</summary>
        public IReadOnlyCollection<SkillDefinition> Skills => skills.Values.ToArray();

        /// <summary>All item overlay behaviors, in execution order (lower Priority first).</summary>
        public IReadOnlyCollection<ItemOverlay> ItemOverlays => InExecutionOrder(overlays.Values);

        /// <summary>Read-only mirrors of vanilla items, sorted by Id.</summary>
        public IReadOnlyCollection<NativeItemDescriptor> NativeItems =>
            native.Items.Values.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();

        /// <summary>Custom and vanilla items (vanilla ones are read-only mirrors), sorted by Id.</summary>
        public IReadOnlyCollection<IItemDescriptor> AllItems => items.Values
            .Select(x => (IItemDescriptor)x.Item)
            .Concat(native.Items.Values)
            .OrderBy(x => x.Id, StringComparer.Ordinal)
            .ToArray();

        /// <summary>Custom and vanilla plugins (vanilla ones are read-only mirrors), sorted by Id.</summary>
        public IReadOnlyCollection<IPluginDescriptor> AllPlugins => plugins.Values
            .Cast<IPluginDescriptor>()
            .Concat(native.Plugins.Values)
            .OrderBy(x => x.Id, StringComparer.Ordinal)
            .ToArray();

        /// <summary>Custom and vanilla skills (vanilla ones are read-only mirrors), sorted by Id.</summary>
        public IReadOnlyCollection<ISkillDescriptor> AllSkills => skills.Values
            .Cast<ISkillDescriptor>()
            .Concat(native.Skills.Values)
            .OrderBy(x => x.Id, StringComparer.Ordinal)
            .ToArray();

        /// <summary>Gets a custom item by id; null if there is none.</summary>
        public ItemRegistration GetItem(string id) =>
            id != null && items.TryGetValue(id, out ItemRegistration value) ? value : null;

        /// <summary>Gets a custom plugin by id; null if there is none.</summary>
        public PluginDefinition GetPlugin(string id) =>
            id != null && plugins.TryGetValue(id, out PluginDefinition value) ? value : null;

        /// <summary>Gets a custom skill by id; null if there is none.</summary>
        public SkillDefinition GetSkill(string id) =>
            id != null && skills.TryGetValue(id, out SkillDefinition value) ? value : null;

        /// <summary>Gets an item by id, custom or vanilla; null if there is none.</summary>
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

        /// <summary>Gets all overlays targeting <paramref name="targetItemId"/>, in execution order.</summary>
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
