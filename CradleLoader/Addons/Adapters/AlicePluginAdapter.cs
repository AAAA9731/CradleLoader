using System;
using System.Collections.Generic;
using System.Linq;
using nel;
using PixelLiner;
using CradleLoader.API;
using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Definitions;
using CradleLoader.Addons.Runtime;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>
    /// Catalog and UI mirror of plugins (the game's Enhancers): only projects definitions into vanilla objects and syncs vanilla state back to
    /// <see cref="FacetRuntime"/>. Gameplay state and effects belong to FacetRuntime.
    /// </summary>
    internal sealed class AlicePluginAdapter
    {
        private readonly AddonCatalog catalog;
        private readonly FacetRuntime runtime;

        private readonly Dictionary<string, PluginBinding> plugins =
            new Dictionary<string, PluginBinding>(StringComparer.Ordinal);

        private readonly Dictionary<string, string> pluginIdsByKey =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private ItemStorage enhancerStorage;
        private ItemStorage preciousStorage;

        internal AlicePluginAdapter(AddonCatalog catalog, FacetRuntime runtime)
        {
            this.catalog = catalog;
            this.runtime = runtime;
        }

        internal void InstallEnhancers()
        {
            if (ENHA.AEh == null)
            {
                return;
            }

            DropStaleBindings();

            // Project vanilla Enhancers from the current catalog first, then install custom plugins, so Enhancers newly built on first install
            // are not mirrored into the catalog as vanilla content.
            List<NativePluginDescriptor> native = ProjectNativeEnhancers();
            InstallCustomPlugins();
            catalog.ReplaceNativePlugins(native);

            if (enhancerStorage != null)
            {
                ApplySavedPlugins(enhancerStorage);
            }
        }

        internal void ObserveEnhancers(ItemStorage precious, ItemStorage storage, bool persist)
        {
            if (storage == null)
            {
                return;
            }

            if (precious != null)
            {
                preciousStorage = precious;
            }

            enhancerStorage = storage;
            foreach (PluginBinding binding in plugins.Values)
            {
                ItemStorage.ObtainInfo info = FindInfo(storage, binding.Item);
                bool obtained = info != null && storage.getCount(binding.Item) > 0;
                bool active = obtained && (info.top_grade & 2) == 2;
                runtime.SyncPlugin(binding.Definition.Id, obtained, active, persist);
            }
        }

        internal void ApplySavedState()
        {
            if (enhancerStorage != null)
            {
                ApplySavedPlugins(enhancerStorage);
            }
        }

        internal bool SetPluginEnabled(string id, bool enabled)
        {
            if (!plugins.TryGetValue(id, out PluginBinding binding) || enhancerStorage == null)
            {
                return false;
            }

            ItemStorage.ObtainInfo info = FindInfo(enhancerStorage, binding.Item);
            if (info == null)
            {
                return false;
            }

            // The write and the vanilla recalculation are wrapped in EnhancerChanged's Enter/Exit, so the recalculation is done by dispatch time (as EnhancerChangedEventArgs promises).
            EnhancerStateWatch.Instance.Enter();
            try
            {
                info.changeGradeForPrecious(WithActiveBit(info.top_grade, enabled));
                RecalculateEnhancers();
            }
            finally
            {
                EnhancerStateWatch.Instance.Exit();
            }

            ObserveEnhancers(preciousStorage, enhancerStorage, true);

            // The game's fineEnhancerStorage clears the "equipped" bit when slots run out: if it does not fit, return false truthfully.
            return !enabled || (info.top_grade & 2) == 2;
        }

        internal bool SetPluginObtained(string id, bool obtained)
        {
            if (!plugins.TryGetValue(id, out PluginBinding binding) || enhancerStorage == null)
            {
                return false;
            }

            EnhancerStateWatch.Instance.Enter();
            try
            {
                int count = enhancerStorage.getCount(binding.Item, -1);
                if (obtained && count == 0)
                {
                    enhancerStorage.Add(binding.Item, 1, 0, true, true);
                    RecalculateEnhancers();
                }
                else if (!obtained && count > 0)
                {
                    // The removed plugin may have been equipped: the game has no such path (REMITEM etc. only call ItemStorage.Reduce, without recalculating),
                    // so without this the used slots and enhancer_bits keep stale values.
                    enhancerStorage.Reduce(binding.Item, count, -1, true);
                    RecalculateEnhancers();
                }
            }
            finally
            {
                EnhancerStateWatch.Instance.Exit();
            }

            ObserveEnhancers(preciousStorage, enhancerStorage, true);
            return obtained == (enhancerStorage.getCount(binding.Item, -1) > 0);
        }

        internal string PluginTitle(ENHA.Enhancer enhancer, bool description)
        {
            if (enhancer == null || !pluginIdsByKey.TryGetValue(enhancer.key, out string id)
                || !plugins.TryGetValue(id, out PluginBinding binding))
            {
                return null;
            }

            return AdapterText.Resolve(
                description ? binding.Definition.DescriptionKey : binding.Definition.TitleKey,
                id);
        }

        /// <summary>Old objects are void after the game reruns initScript; drop bindings pointing to them before reinstalling.</summary>
        private void DropStaleBindings()
        {
            string[] stale = plugins
                .Where(x => !ReferenceEquals(ENHA.Get(x.Value.Enhancer.key), x.Value.Enhancer)
                    || !ReferenceEquals(NelItem.GetById(x.Value.Item.key, true), x.Value.Item))
                .Select(x => x.Key)
                .ToArray();
            foreach (string id in stale)
            {
                pluginIdsByKey.Remove(plugins[id].Enhancer.key);
                plugins.Remove(id);
            }
        }

        private List<NativePluginDescriptor> ProjectNativeEnhancers()
        {
            var native = new List<NativePluginDescriptor>();
            foreach (ENHA.Enhancer enhancer in ENHA.AEh.ToArray())
            {
                if (enhancer == null || pluginIdsByKey.ContainsKey(enhancer.key))
                {
                    continue;
                }

                string itemKey = ENHA.enhancer_item_header + enhancer.key;
                native.Add(new NativePluginDescriptor(
                    NativeFacetId.Plugin(enhancer.key),
                    NativeItemId.FromKey(itemKey),
                    enhancer.key,
                    AdapterSafe.Read(() => enhancer.title, enhancer.key),
                    AdapterSafe.Read(() => enhancer.descript, string.Empty),
                    enhancer.key,
                    enhancer.cost));
            }

            return native;
        }

        private void InstallCustomPlugins()
        {
            foreach (PluginDefinition definition in catalog.Plugins.OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                if (plugins.TryGetValue(definition.Id, out PluginBinding existing))
                {
                    // On first install the icon atlas may not be ready, so retry every time (already placed ones return directly).
                    ApplyCustomIcon(definition, existing.Enhancer, existing.Item);
                    continue;
                }

                try
                {
                    string key = AdapterKey.For("plugin", definition.Id);
                    string itemKey = ENHA.enhancer_item_header + key;
                    ENHA.Enhancer enhancer = ENHA.Get(key) ?? CreateEnhancer(key, definition);
                    NelItem item = NelItem.GetById(itemKey, true) ?? CreateEnhancerItem(itemKey);
                    ApplyCustomIcon(definition, enhancer, item);
                    item.value = definition.Cost;
                    plugins.Add(definition.Id, new PluginBinding(definition, enhancer, item));
                    pluginIdsByKey[key] = definition.Id;
                }
                catch (Exception ex)
                {
                    AddonDiagnostics.Report(ex, "installing Addons plugin " + definition.Id);
                }
            }
        }

        private static ENHA.Enhancer CreateEnhancer(string key, PluginDefinition definition)
        {
            var enhancer = new ENHA.Enhancer(key, ResolveEnhancerFrame(definition.Icon))
            {
                cost = definition.Cost,
                ehbit = 0,
                tx_suffix = key,
            };
            ENHA.AEh.Add(enhancer);
            return enhancer;
        }

        private static NelItem CreateEnhancerItem(string itemKey) => NelItem.CreateItemEntry(
            itemKey,
            new NelItem(itemKey, 0, 600, 1)
            {
                category = (NelItem.CATEG)10485761u,
                FnGetName = NelItem.fnGetNameEnhancer,
                FnGetDesc = NelItem.fnGetDescEnhancer,
                FnGetDetail = NelItem.fnGetDetailEnhancer,
            },
            ushort.MaxValue);

        private void ApplySavedPlugins(ItemStorage storage)
        {
            foreach (PluginBinding binding in plugins.Values)
            {
                ItemStorage.ObtainInfo info = FindInfo(storage, binding.Item);
                if (runtime.IsObtained(binding.Definition.Id) && info == null)
                {
                    storage.Add(binding.Item, 1, 0, true, true);
                    info = FindInfo(storage, binding.Item);
                }

                if (info != null)
                {
                    info.changeGradeForPrecious(
                        WithActiveBit(info.top_grade, runtime.IsEnabled(binding.Definition.Id)));
                }
            }

            // The game's fineEnhancerStorage clears the equipped bit of plugins that do not fit and recounts ENHA.using_slot.
            if (preciousStorage != null)
            {
                ENHA.fineEnhancerStorage(preciousStorage, storage);
            }

            ObserveEnhancers(preciousStorage, storage, false);
        }

        /// <summary>
        /// Vanilla recalculation after writing plugins (same as Recalculate in <c>CLGameEnhancersAPI</c>): <c>fineEnhancerStorage</c> recounts <c>ENHA.using_slot</c>,
        /// rebuilds <c>enhancer_bits</c> and clears equipped bits that do not fit; <c>resetSkillConnectionWhole</c> applies the effects in <c>enhancer_bits</c> (anchor, singletask, etc.) to stats.
        /// Without the fine storage the slots cannot be recalculated, so only the second step runs.
        /// </summary>
        private void RecalculateEnhancers()
        {
            if (preciousStorage != null)
            {
                ENHA.fineEnhancerStorage(preciousStorage, enhancerStorage);
            }

            M2PrSkill.resetSkillConnectionWhole();
        }

        /// <summary>The game marks equipped with bit 2 of top_grade (<c>&amp; 2</c>).</summary>
        private static int WithActiveBit(int grade, bool active) => active ? grade | 2 : grade & ~2;

        private static ItemStorage.ObtainInfo FindInfo(ItemStorage storage, NelItem item) =>
            storage.getWholeInfoDictionary().TryGetValue(item, out ItemStorage.ObtainInfo info) ? info : null;

        /// <summary>Res images: the plugin list uses a frame appended to enhancer_icon, and plugin items in the inventory use an index appended to the item icons.</summary>
        private static void ApplyCustomIcon(PluginDefinition definition, ENHA.Enhancer enhancer, NelItem item)
        {
            if (definition.IconImage == null)
            {
                return;
            }

            PxlFrame frame = AliceIconAtlas.EnhancerFrame("plugin:" + definition.Id, definition.IconImage);
            if (frame != null)
            {
                enhancer.PF = frame;
            }

            if (AliceIconAtlas.TryItemIcon("plugin:" + definition.Id, definition.IconImage, out int index))
            {
                item.specific_icon_id = index;
                item.SpecificColor = new UnityEngine.Color32(255, 255, 255, 255);
            }
        }

        private static PxlFrame ResolveEnhancerFrame(string icon)
        {
            if (ENHA.SqImgIcon == null)
            {
                return null;
            }

            return string.IsNullOrWhiteSpace(icon)
                ? ENHA.SqImgIcon.getFrame(0)
                : ENHA.SqImgIcon.getFrameByName(icon) ?? ENHA.SqImgIcon.getFrame(0);
        }

        private sealed class PluginBinding
        {
            internal PluginBinding(PluginDefinition definition, ENHA.Enhancer enhancer, NelItem item)
            {
                Definition = definition;
                Enhancer = enhancer;
                Item = item;
            }

            internal PluginDefinition Definition { get; }

            internal ENHA.Enhancer Enhancer { get; }

            internal NelItem Item { get; }
        }
    }
}
