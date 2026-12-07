using System;
using System.Collections.Generic;
using nel;
using CradleLoader.API;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        public static partial class Game
        {
            /// <summary>
            /// In-game plugins (the game's <c>ENHA.Enhancer</c>): catalog lookup, slots, and the obtain/remove/enable writes that need care around pitfalls.
            /// Plugin definitions are built once at asset load and not rebuilt on new game/load; "obtained" means the matching item is in enhancer storage, "enabled" depends on that item's grade.
            /// State changes (by anyone) publish <see cref="Callbacks.EnhancerChanged"/>.
            /// </summary>
            public static class Enhancers
            {
                /// <summary>Item key in valuables storage that represents "plugin slots"; total slots is how many are held.</summary>
                const string SlotItemKey = "enhancer_slot";

                /// <summary>Gets a plugin definition by stable key name; <c>null</c> when the current game version lacks the plugin or the catalog is not loaded yet.</summary>
                public static ENHA.Enhancer Find(string enhancerKey)
                    => string.IsNullOrEmpty(enhancerKey) || ENHA.AEh == null ? null : ENHA.Get(enhancerKey);

                /// <summary>Gets all plugins defined by the current game version, in the definition order of the game's <c>ENHA.AEh</c>; an empty list before the catalog is initialized.</summary>
                public static IReadOnlyList<ENHA.Enhancer> GetAll()
                {
                    List<ENHA.Enhancer> definitions = ENHA.AEh;
                    return definitions == null ? Array.Empty<ENHA.Enhancer>() : definitions.ToArray();
                }

                /// <summary>The plugin's item definition (key <c>Enhancer_&lt;key&gt;</c>); <c>null</c> when there is no matching item.</summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> is <c>null</c>.</exception>
                public static NelItem GetItem(ENHA.Enhancer enhancer)
                    => Items.Find(ENHA.enhancer_item_header + Require(enhancer).key);

                /// <summary>
                /// Total slots available for enabling plugins in the current save, i.e. how many <c>enhancer_slot</c> are held in valuables storage; 0 when no save is loaded.
                /// Computed from storage each time rather than reading the game's cached <c>ENHA.max_slot</c>, which is accurate only after <c>fineEnhancerStorage</c> has run.
                /// </summary>
                public static int SlotCapacity
                {
                    get
                    {
                        ItemStorage precious = GameBinding.PreciousStorage;
                        NelItem slotItem = Items.Find(SlotItemKey);
                        return precious == null || slotItem == null ? 0 : precious.getCount(slotItem);
                    }
                }

                /// <summary>Slots used by enabled plugins, i.e. the sum of <c>cost</c> of all enabled ones; computed from storage each time.</summary>
                public static int UsedSlots
                {
                    get
                    {
                        ItemStorage storage = GameBinding.EnhancerStorage;
                        if (storage == null || ENHA.AEh == null)
                        {
                            return 0;
                        }

                        int used = 0;
                        foreach (KeyValuePair<NelItem, ItemStorage.ObtainInfo> entry in storage.getWholeInfoDictionary())
                        {
                            if (entry.Value != null && IsActiveGrade(entry.Value.top_grade))
                            {
                                used += ENHA.Get(entry.Key)?.cost ?? 0;
                            }
                        }

                        return used;
                    }
                }

                /// <summary>Remaining slots; total minus used, never below zero (old saves may have leftover over-limit enabled plugins).</summary>
                public static int RemainingSlots => Math.Max(0, SlotCapacity - UsedSlots);

                /// <summary>Whether the current save has obtained the plugin (its item is in enhancer storage); <c>false</c> when storage is not built yet.</summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> is <c>null</c>.</exception>
                public static bool IsObtained(ENHA.Enhancer enhancer) => ObtainInfoOf(Require(enhancer)) != null;

                /// <summary>
                /// Whether the current save has the plugin enabled. Enabled state is bit 1 (value 2) of <c>ObtainInfo.top_grade</c>; bit 0 is the favorite state, and the two are independent.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> is <c>null</c>.</exception>
                public static bool IsActive(ENHA.Enhancer enhancer)
                    => ObtainInfoOf(Require(enhancer)) is { } info && IsActiveGrade(info.top_grade);

                /// <summary>
                /// Whether the plugin can be enabled now, with the reason if not; only queries, does not change grade or slots, and does not trigger recalculation. Returns <see cref="GameEnhancerActivationStatus.Active"/> when already enabled.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> is <c>null</c>.</exception>
                public static GameEnhancerActivationStatus GetActivationStatus(ENHA.Enhancer enhancer)
                {
                    Require(enhancer);
                    if (GameBinding.EnhancerStorage == null)
                    {
                        return GameEnhancerActivationStatus.StorageUnavailable;
                    }

                    ItemStorage.ObtainInfo info = ObtainInfoOf(enhancer);
                    if (info == null)
                    {
                        return GameEnhancerActivationStatus.NotObtained;
                    }

                    if (IsActiveGrade(info.top_grade))
                    {
                        return GameEnhancerActivationStatus.Active;
                    }

                    // The vanilla UI does not allow switching plugins at combat boundaries.
                    if (EnemySummoner.isActiveBorder())
                    {
                        return GameEnhancerActivationStatus.RejectedByState;
                    }

                    return enhancer.cost <= RemainingSlots
                        ? GameEnhancerActivationStatus.Inactive
                        : GameEnhancerActivationStatus.NotEnoughSlots;
                }

                /// <summary>
                /// Obtains the plugin through the game's <c>NelItemManager.getItem</c> (which records obtain_count and picks the right storage) instead of adding to storage directly.
                /// Returns <c>false</c> when already owned or the world is not built yet. <paramref name="notify"/> only controls whether the vanilla pickup notice is shown.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> is <c>null</c>.</exception>
                public static bool Obtain(ENHA.Enhancer enhancer, bool notify = false)
                {
                    if (IsObtained(enhancer))
                    {
                        return false;
                    }

                    NelItem item = GetItem(enhancer);
                    NelItemManager manager = GameBinding.ItemManager;
                    if (item == null || manager == null)
                    {
                        return false;
                    }

                    EnhancerStateWatch.Instance.Enter();
                    try
                    {
                        manager.getItem(item, 1, 0, notify);
                    }
                    finally
                    {
                        EnhancerStateWatch.Instance.Exit();
                    }

                    return IsObtained(enhancer);
                }

                /// <summary>
                /// Removes the plugin: if enabled, disables it and recalculates first, then removes it from enhancer storage only (not via <c>reduceItem</c>, which walks every storage).
                /// Returns whether state actually changed; <c>false</c> when not owned or the world is not built yet.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> is <c>null</c>.</exception>
                public static bool Revoke(ENHA.Enhancer enhancer)
                {
                    if (!IsObtained(enhancer))
                    {
                        return false;
                    }

                    ItemStorage storage = GameBinding.EnhancerStorage;
                    NelItem item = GetItem(enhancer);
                    if (storage == null || item == null)
                    {
                        return false;
                    }

                    EnhancerStateWatch.Instance.Enter();
                    try
                    {
                        // Stop if disabling failed, to avoid a half state of "removed but stats still counted as enabled".
                        if (IsActive(enhancer) && !WriteActiveGrade(enhancer, false))
                        {
                            return false;
                        }

                        storage.Reduce(item, 1, -1);
                        Recalculate();
                    }
                    finally
                    {
                        EnhancerStateWatch.Instance.Exit();
                    }

                    return !IsObtained(enhancer);
                }

                /// <summary>
                /// Enables or disables the plugin and returns the definite result: <see cref="GameEnhancerActivationStatus.Active"/> after enabling,
                /// <see cref="GameEnhancerActivationStatus.Inactive"/> after disabling; the same status when already in the target state; the specific reason when refused.
                /// Enabling checks ownership, slots and vanilla restrictions and always keeps the favorite bit; after writing, the vanilla recalculation runs, and <see cref="Callbacks.EnhancerChanged"/> is published only after it.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> is <c>null</c>.</exception>
                public static GameEnhancerActivationStatus SetActive(ENHA.Enhancer enhancer, bool active)
                {
                    GameEnhancerActivationStatus status = GetActivationStatus(enhancer);
                    if (active && status != GameEnhancerActivationStatus.Inactive)
                    {
                        // Only Inactive can be enabled; other statuses (already enabled, not obtained, not enough slots, refused, storage not ready) are returned as is.
                        return status;
                    }

                    if (!active)
                    {
                        if (status != GameEnhancerActivationStatus.Active)
                        {
                            return status;
                        }

                        // Disabling is also subject to the vanilla "no changes at combat boundaries" rule; when enabled, the query above short-circuits to Active and never reports it.
                        if (EnemySummoner.isActiveBorder())
                        {
                            return GameEnhancerActivationStatus.RejectedByState;
                        }
                    }

                    EnhancerStateWatch.Instance.Enter();
                    try
                    {
                        if (!WriteActiveGrade(enhancer, active) || !Recalculate())
                        {
                            return GameEnhancerActivationStatus.Failed;
                        }
                    }
                    finally
                    {
                        EnhancerStateWatch.Instance.Exit();
                    }

                    return IsActive(enhancer) ? GameEnhancerActivationStatus.Active : GameEnhancerActivationStatus.Inactive;
                }

                static ENHA.Enhancer Require(ENHA.Enhancer enhancer)
                    => enhancer ?? throw new ArgumentNullException(nameof(enhancer));

                /// <summary>Enabled state is bit 1 (value 2) of grade; bit 0 is favorite and must be masked out when reading.</summary>
                static bool IsActiveGrade(int grade) => (grade & 2) == 2;

                /// <summary>Gets the plugin's record in enhancer storage; <c>null</c> when not obtained or storage is not ready.</summary>
                static ItemStorage.ObtainInfo ObtainInfoOf(ENHA.Enhancer enhancer)
                {
                    ItemStorage storage = GameBinding.EnhancerStorage;
                    NelItem item = Items.Find(ENHA.enhancer_item_header + enhancer.key);
                    return storage == null || item == null ? null : storage.getInfo(item);
                }

                /// <summary>Writes the enabled bit, carrying the favorite bit over unchanged (both share one grade value).</summary>
                static bool WriteActiveGrade(ENHA.Enhancer enhancer, bool active)
                {
                    ItemStorage.ObtainInfo info = ObtainInfoOf(enhancer);
                    if (info == null)
                    {
                        return false;
                    }

                    int favouriteBit = info.top_grade & 1;
                    info.changeGradeForPrecious(active ? favouriteBit | 2 : favouriteBit);
                    return true;
                }

                /// <summary>
                /// Vanilla recalculation after writing state: <c>fineEnhancerStorage</c> fixes invalid enabled plugins beyond the slot limit and rebuilds <c>enhancer_bits</c>,
                /// and <c>resetSkillConnectionWhole</c> brings stat/skill connections up to date. Returns <c>false</c> when storage is not built yet.
                /// </summary>
                static bool Recalculate()
                {
                    ItemStorage precious = GameBinding.PreciousStorage;
                    ItemStorage enhancerStorage = GameBinding.EnhancerStorage;
                    if (precious == null || enhancerStorage == null)
                    {
                        return false;
                    }

                    ENHA.fineEnhancerStorage(precious, enhancerStorage);
                    M2PrSkill.resetSkillConnectionWhole();
                    return true;
                }
            }
        }
    }
}
