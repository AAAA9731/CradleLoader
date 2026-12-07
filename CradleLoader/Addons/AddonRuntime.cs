using System;
using System.Collections.Generic;
using System.Reflection;
using nel;
using CradleLoader.Addons.Adapters;
using CradleLoader.Addons.Authoring;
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

            // Chest prizes can be plugins or skill books, whose items are only built in the two steps above, so fill them again here.
            try
            {
                AliceChestAdapter.Refresh();
            }
            catch (Exception ex)
            {
                AddonDiagnostics.Report(ex, "filling Addons chests");
            }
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

        /// <summary>With <paramref name="probe"/> true, only answers whether it can be used, without running or notifying.</summary>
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

        internal static CustomVanillaUse BeginCustomVanillaUse(string nativeKey, int grade) =>
            items?.BeginCustomVanillaUse(nativeKey, grade);

        internal static void CompleteCustomVanillaUse(object state, int nativeResult) =>
            items?.CompleteCustomVanillaUse(state as CustomVanillaUse, nativeResult);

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

        internal static bool EquipStaff(string id, int grade)
        {
            // Grades 0 to 4, matching the 5 slots of the game's Aapplied_damage.
            if (grade < 0 || grade > 4 || Catalog?.GetItem(id)?.Item.Kind != AddonItemKind.Staff)
            {
                return false;
            }

            PR player = API.GameBinding.Player;
            if (player == null || !AliceStaffAdapter.TryGet(AdapterKey.For("item", id), out CaneManager.CaneItem cane))
            {
                return false;
            }

            player.Skill.switchCane(cane, grade);
            return true;
        }

        /// <summary>After the save changes or an item unlocks, realigns both projections to the save state.</summary>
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

        /// <summary>Ends this run's plugin and skill behaviors before returning to the title or loading, so the old session does not leak into the next.</summary>
        private static void OnWorldEnded(object sender, WorldEndedEventArgs data) => Infra.CallbackRuntime.Enqueue(() => facets?.EndSessions());

        /// <summary>A new game or load changed the save data: applies this run's state back to vanilla objects.</summary>
        private static void OnWorldStarted(object sender, WorldStartedEventArgs data)
            => Infra.CallbackRuntime.Enqueue(() =>
            {
                facets?.EndSessions();
                ApplySavedState();
            });

        // Game callbacks fire synchronously in the game's call stack; this work writes back vanilla state, so it is deferred to CradleLoader's next per-frame dispatch.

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
