using System;
using System.Collections.Generic;
using System.Reflection;
using nel;
using CradleLoader.Addons.Adapters;
using CradleLoader.Addons.Catalog;
using CradleLoader.Addons.Runtime;
using CradleLoader.API;

namespace CradleLoader.Addons
{
    internal static class AddonRuntime
    {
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

        internal static void Initialize(IEnumerable<Assembly> assemblies)
        {
            if (Catalog != null)
            {
                return;
            }

            modifiers = new ModifierEngine();
            state = new AddonStateStore(() => CLAPI.Save.Get<AddonSaveData>());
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

        private static void InstallEnhancers()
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

        private static void InstallSkills()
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

        /// <summary><paramref name="probe"/> 为真时只回答能不能用，不执行、不通知。</summary>
        internal static bool TryExecuteCustomItem(string nativeKey, int grade, bool probe, out int result)
        {
            result = 0;
            if (items != null && items.TryExecuteCustom(nativeKey, grade, probe, out result))
            {
                return true;
            }

            return skillAdapter != null && skillAdapter.TryUseSkillBook(nativeKey, probe, out result);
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

        internal static bool TriggerSkill(string id) => facets != null && facets.TriggerSkill(id);

        /// <summary>存档换档或物品解锁后，把两侧投影重新对齐到存档状态。</summary>
        private static void ApplySavedState()
        {
            pluginAdapter?.ApplySavedState();
            skillAdapter?.ApplySavedState();
        }

        private static void RegisterCallbacks()
        {
            CLAPI.Game.Callbacks.ItemObtained += OnItemObtained;
            CLAPI.Game.Callbacks.WorldStarted += OnWorldStarted;
            CLAPI.Game.Callbacks.WorldEnded += OnWorldEnded;
        }

        /// <summary>回标题或读档前结束这一局的插件与技能行为，免得旧会话留到下一局。</summary>
        private static void OnWorldEnded(object sender, WorldEndedEventArgs data) => Infra.CallbackRuntime.Enqueue(() => facets?.EndSessions());

        /// <summary>新游戏或读档换了存档数据：把这一局的状态套回原版对象。</summary>
        private static void OnWorldStarted(object sender, WorldStartedEventArgs data)
            => Infra.CallbackRuntime.Enqueue(() =>
            {
                facets?.EndSessions();
                ApplySavedState();
            });

        // 游戏回调都在原版调用栈里同步发；这里的活会回写原版状态，排到 CradleLoader 的下一次每帧派发再做。

        private static void OnItemObtained(object sender, ItemObtainedEventArgs data)
        {
            if (data?.Item != null && items != null && items.TryResolveCustomId(data.Item.key, out string itemId))
            {
                Infra.CallbackRuntime.Enqueue(() =>
                {
                    facets?.UnlockOwnedFacets(itemId, false);
                    ApplySavedState();
                });
            }
        }
    }
}
