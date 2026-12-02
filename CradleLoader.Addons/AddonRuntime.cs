using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using nel;
using CradleLoader.Addons.Adapters;
using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Runtime;
using CradleLoader.API;
using CradleLoader.Save;

namespace CradleLoader.Addons
{
    internal static class AddonRuntime
    {
        private static SaveHandle<AddonSaveData> save;
        private static AddonStateStore state;
        private static ModifierEngine modifiers;
        private static FacetRuntime facets;
        private static AliceItemCatalogAdapter items;
        private static AlicePluginAdapter pluginAdapter;
        private static AliceSkillAdapter skillAdapter;

        internal static AddonCatalog Catalog { get; private set; }

        internal static bool IsReady => Catalog != null;

        internal static bool IsGameAdapterInstalled { get; private set; }

        internal static IModifierSink Modifiers => modifiers;

        internal static IAddonStateStore State => state;

        internal static void RegisterPersistence()
        {
            if (save == null)
            {
                save = SaveAPI.Register<AddonSaveData>("cl.addons/state", 1);
            }
        }

        internal static void Initialize(IEnumerable<Assembly> assemblies)
        {
            if (Catalog != null)
            {
                return;
            }

            RegisterPersistence();
            modifiers = new ModifierEngine();
            state = new AddonStateStore(() => save.Current);
            Catalog = AddonCatalogBuilder.Discover(assemblies ?? Array.Empty<Assembly>(), modifiers, state);
            facets = new FacetRuntime(Catalog, state);
            items = new AliceItemCatalogAdapter(Catalog);
            pluginAdapter = new AlicePluginAdapter(Catalog, facets);
            skillAdapter = new AliceSkillAdapter(Catalog, facets);
            RegisterCallbacks();
            TryInstallGameAdapter();
        }


        internal static void TryInstallGameAdapter()
        {
            if (items == null)
            {
                return;
            }

            try
            {
                IsGameAdapterInstalled = items.TryInstall();
            }
            catch (Exception ex)
            {
                IsGameAdapterInstalled = false;
                AddonDiagnostics.Report(ex, "installing the Addons item adapter");
            }

            InstallEnhancers();
            InstallSkills();
        }

        internal static void InstallEnhancers()
        {
            try
            {
                pluginAdapter?.InstallEnhancers();
            }
            catch (Exception ex)
            {
                AddonDiagnostics.Report(ex, "installing Addons Enhancers");
            }
        }

        internal static void InstallSkills()
        {
            try
            {
                skillAdapter?.InstallSkills();
            }
            catch (Exception ex)
            {
                AddonDiagnostics.Report(ex, "installing Addons skills");
            }
        }

        internal static void ObserveEnhancers(ItemStorage precious, ItemStorage enhancer) =>
            pluginAdapter?.ObserveEnhancers(precious, enhancer, true);

        internal static bool TryExecuteCustomItem(string nativeKey, int grade, out int result)
        {
            result = 0;
            if (items != null && items.TryExecuteCustom(nativeKey, grade, out result))
            {
                return true;
            }

            return skillAdapter != null && skillAdapter.TryUseSkillBook(nativeKey, out result);
        }

        internal static NativeItemUseInvocation BeginNativeItemUse(string nativeKey, int grade) =>
            items?.BeginNative(nativeKey, grade);

        internal static void CompleteNativeItemUse(NativeItemUseInvocation invocation, int nativeResult) =>
            items?.CompleteNative(invocation, nativeResult);

        internal static bool IsCustomNativeItem(string nativeKey) => items != null && items.IsCustom(nativeKey);

        internal static void NotifyOwnerItemUsed(string itemId, ItemUseResult result)
        {
            if (result != ItemUseResult.Succeeded)
            {
                return;
            }

            facets?.UnlockOwnedFacets(itemId, true);
            ApplySavedState();
        }

        internal static string PluginText(ENHA.Enhancer enhancer, bool description) =>
            pluginAdapter?.PluginTitle(enhancer, description);

        internal static string SkillText(PrSkill skill, bool description) =>
            skillAdapter?.SkillTitle(skill, description);

        internal static List<SkillSerializationState> SuppressCustomSkills() =>
            skillAdapter?.SuppressCustomSkills();

        internal static void RestoreCustomSkills(IEnumerable<SkillSerializationState> states) =>
            skillAdapter?.RestoreCustomSkills(states);

        internal static bool SetPluginEnabled(string id, bool enabled) =>
            pluginAdapter != null && pluginAdapter.SetPluginEnabled(id, enabled);

        internal static bool SetPluginObtained(string id, bool obtained) =>
            pluginAdapter != null && pluginAdapter.SetPluginObtained(id, obtained);

        internal static bool SetSkillEnabled(string id, bool enabled) =>
            skillAdapter != null && skillAdapter.SetSkillEnabled(id, enabled);

        internal static bool SetSkillObtained(string id, bool obtained) =>
            skillAdapter != null && skillAdapter.SetSkillObtained(id, obtained);

        internal static ValueTask<SkillExecutionResult> ExecuteSkillAsync(string id, CancellationToken token) =>
            facets == null
                ? new ValueTask<SkillExecutionResult>(SkillExecutionResult.Rejected)
                : facets.ExecuteSkillAsync(id, token);

        internal static void Shutdown()
        {
            CLAPI.Game.Callbacks.MapChanged -= OnMapChanged;
            CLAPI.Game.Callbacks.ItemObtained -= OnItemObtained;
            if (save != null)
            {
                save.Replaced -= OnSaveReplaced;
            }
            pluginAdapter?.Dispose();
            skillAdapter?.Dispose();
            items?.Dispose();
            facets?.Dispose();
            pluginAdapter = null;
            skillAdapter = null;
            items = null;
            facets = null;
            state = null;
            modifiers = null;
            Catalog = null;
            IsGameAdapterInstalled = false;
        }

        /// <summary>存档换档或物品解锁后，把两侧投影重新对齐到存档状态。</summary>
        private static void ApplySavedState()
        {
            pluginAdapter?.ApplySavedState();
            skillAdapter?.ApplySavedState();
        }

        private static void RegisterCallbacks()
        {
            CLAPI.Game.Callbacks.MapChanged += OnMapChanged;
            CLAPI.Game.Callbacks.ItemObtained += OnItemObtained;
            save.Replaced += OnSaveReplaced;
        }

        /// <summary>新游戏、读档或丢弃分区换掉了存档数据：把这一局的状态套回原版对象。</summary>
        private static void OnSaveReplaced(object sender, EventArgs e) => ApplySavedState();

        private static void OnMapChanged(object sender, MapChangedCallbackData data) => facets?.CancelExecutions();

        private static void OnItemObtained(object sender, ItemObtainedCallbackData data)
        {
            if (data?.Item != null && items != null && items.TryResolveCustomId(data.Item.Key, out string itemId))
            {
                facets?.UnlockOwnedFacets(itemId, false);
                ApplySavedState();
            }
        }
    }
}
