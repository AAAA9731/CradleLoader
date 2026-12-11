using System;
using CradleLoader.Infra;

namespace CradleLoader.API
{
    /// <summary>
    /// Subscription table behind one callback event; the public <c>event</c> only forwards add/remove here.
    /// Patches publish synchronously inside the vanilla call stack, each subscriber in its own try/catch; exceptions are reported through <see cref="CradleLoader.Errors.ErrorsAPI.Report"/> without affecting other subscribers or the vanilla flow.
    /// The payload is built only when there are subscribers; internal subscribers (<see cref="AddEarly"/>) are called before public ones. Unity main thread only, no locking.
    /// </summary>
    internal sealed class GameCallbackChannel<TData> where TData : GameEventArgs
    {
        /// <summary>Name shown in error reports, built at construction so dispatching allocates no strings.</summary>
        readonly string label;

        event EventHandler<TData> handlers;

        // Early subscribers from CradleLoader's own subsystems, called before handlers on dispatch.
        event EventHandler<TData> earlyHandlers;

        /// <param name="name">Event name shown in diagnostics, e.g. <c>MapChanged</c>.</param>
        internal GameCallbackChannel(string name)
        {
            label = "Callback: " + name;
        }

        internal bool HasSubscribers => handlers != null || earlyHandlers != null;

        internal void Add(EventHandler<TData> handler) => handlers += handler;

        internal void Remove(EventHandler<TData> handler) => handlers -= handler;

        /// <summary>Internal early subscription: called before public subscribers in the same dispatch, so CradleLoader's own subsystems update state (e.g. rebuild strings) before mods.</summary>
        internal void AddEarly(EventHandler<TData> handler) => earlyHandlers += handler;

        /// <summary>Publishes the event once on the spot; <paramref name="factory"/> is called only when there are subscribers, and this publish is dropped if building fails.</summary>
        internal void Publish(Func<TData> factory)
        {
            if (!HasSubscribers)
            {
                return;
            }

            TData data;
            try
            {
                data = factory();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "Building payload for " + label);
                return;
            }

            if (data == null)
            {
                return;
            }

            // Early subscribers run first, then public ones; each batch takes a snapshot of its table before calling.
            InvokeEach(earlyHandlers, data);
            InvokeEach(handlers, data);
        }

        void InvokeEach(EventHandler<TData> current, TData data)
        {
            if (current == null)
            {
                return;
            }

            // Call one by one rather than current(null, data) directly: a multicast delegate stops at the first exception and later subscribers would miss it.
            foreach (Delegate handler in current.GetInvocationList())
            {
                CallbackRuntime.Invoke((EventHandler<TData>)handler, null, data, label);
            }
        }
    }

    /// <summary>Subscription tables behind the static events on <see cref="CLAPI.Game.Callbacks"/>, for patches to publish to directly.</summary>
    internal static class GameCallbackChannels
    {
        // World lifecycle and saves
        internal static readonly GameCallbackChannel<WorldStartedEventArgs> WorldStarted = new(nameof(WorldStarted));
        internal static readonly GameCallbackChannel<WorldEndedEventArgs> WorldEnded = new(nameof(WorldEnded));
        internal static readonly GameCallbackChannel<SaveFailedEventArgs> SaveFailed = new(nameof(SaveFailed));
        internal static readonly GameCallbackChannel<SaveWrittenEventArgs> SaveWritten = new(nameof(SaveWritten));
        internal static readonly GameCallbackChannel<AutosaveCompletedEventArgs> AutosaveCompleted = new(nameof(AutosaveCompleted));

        // Language and input
        internal static readonly GameCallbackChannel<LocaleChangedEventArgs> LocaleChanged = new(nameof(LocaleChanged));
        internal static readonly GameCallbackChannel<ActionPressedEventArgs> ActionPressed = new(nameof(ActionPressed));
        internal static readonly GameCallbackChannel<ActionReleasedEventArgs> ActionReleased = new(nameof(ActionReleased));

        // Maps
        internal static readonly GameCallbackChannel<MapChangedEventArgs> MapChanged = new(nameof(MapChanged));
        internal static readonly GameCallbackChannel<MapEventArgs> PlayerMapReady = new(nameof(PlayerMapReady));
        internal static readonly GameCallbackChannel<MapEventArgs> MapClosed = new(nameof(MapClosed));
        internal static readonly GameCallbackChannel<MapEventArgs> MapActionInitialized = new(nameof(MapActionInitialized));
        internal static readonly GameCallbackChannel<MapEventArgs> MapActionClosed = new(nameof(MapActionClosed));

        // Day/night, weather, danger level
        internal static readonly GameCallbackChannel<DayNightChangedEventArgs> DayNightChanged = new(nameof(DayNightChanged));
        internal static readonly GameCallbackChannel<NightLevelChangedEventArgs> NightLevelChanged = new(nameof(NightLevelChanged));
        internal static readonly GameCallbackChannel<DangerLevelChangedEventArgs> DangerLevelChanged = new(nameof(DangerLevelChanged));
        internal static readonly GameCallbackChannel<WeatherChangedEventArgs> WeatherChanged = new(nameof(WeatherChanged));

        // Story events and menus
        internal static readonly GameCallbackChannel<StoryEventArgs> EventOpened = new(nameof(EventOpened));
        internal static readonly GameCallbackChannel<StoryEventArgs> EventClosed = new(nameof(EventClosed));
        internal static readonly GameCallbackChannel<GameMenuEventArgs> GameMenuOpened = new(nameof(GameMenuOpened));
        internal static readonly GameCallbackChannel<GameMenuEventArgs> GameMenuClosed = new(nameof(GameMenuClosed));

        // Items, storages and currency
        internal static readonly GameCallbackChannel<ItemObtainedEventArgs> ItemObtained = new(nameof(ItemObtained));
        internal static readonly GameCallbackChannel<DropCreatedEventArgs> DropCreated = new(nameof(DropCreated));
        internal static readonly GameCallbackChannel<InventoryChangedEventArgs> ItemAdded = new(nameof(ItemAdded));
        internal static readonly GameCallbackChannel<InventoryChangedEventArgs> ItemRemoved = new(nameof(ItemRemoved));
        internal static readonly GameCallbackChannel<ItemsTransferredEventArgs> ItemsTransferred = new(nameof(ItemsTransferred));
        internal static readonly GameCallbackChannel<StorageClearedEventArgs> StorageCleared = new(nameof(StorageCleared));
        internal static readonly GameCallbackChannel<ItemUsedEventArgs> ItemUsed = new(nameof(ItemUsed));
        internal static readonly GameCallbackChannel<MoneyChangedEventArgs> MoneyChanged = new(nameof(MoneyChanged));

        // Quests and story flags
        internal static readonly GameCallbackChannel<QuestChangedEventArgs> QuestStarted = new(nameof(QuestStarted));
        internal static readonly GameCallbackChannel<QuestChangedEventArgs> QuestUpdated = new(nameof(QuestUpdated));
        internal static readonly GameCallbackChannel<QuestChangedEventArgs> QuestCompleted = new(nameof(QuestCompleted));
        internal static readonly GameCallbackChannel<QuestRemovedEventArgs> QuestRemoved = new(nameof(QuestRemoved));
        internal static readonly GameCallbackChannel<FocusedQuestChangedEventArgs> FocusedQuestChanged = new(nameof(FocusedQuestChanged));
        internal static readonly GameCallbackChannel<StoryFlagChangedEventArgs> StoryFlagChanged = new(nameof(StoryFlagChanged));

        // Audio
        internal static readonly GameCallbackChannel<BgmChangedEventArgs> BgmChanged = new(nameof(BgmChanged));
        internal static readonly GameCallbackChannel<BgmPlaybackChangedEventArgs> BgmPlaybackChanged = new(nameof(BgmPlaybackChanged));
        internal static readonly GameCallbackChannel<SoundPlayedEventArgs> SoundPlayed = new(nameof(SoundPlayed));
        internal static readonly GameCallbackChannel<VolumeChangedEventArgs> VolumeChanged = new(nameof(VolumeChanged));

        // Actors and combat
        internal static readonly GameCallbackChannel<DamageAppliedEventArgs> DamageApplied = new(nameof(DamageApplied));
        internal static readonly GameCallbackChannel<HpDamageAppliedEventArgs> HpDamageApplied = new(nameof(HpDamageApplied));
        internal static readonly GameCallbackChannel<MpDamageAppliedEventArgs> MpDamageApplied = new(nameof(MpDamageApplied));
        internal static readonly GameCallbackChannel<RecoveryAppliedEventArgs> RecoveryApplied = new(nameof(RecoveryApplied));
        internal static readonly GameCallbackChannel<KnockbackAppliedEventArgs> KnockbackApplied = new(nameof(KnockbackApplied));
        internal static readonly GameCallbackChannel<StatusChangedEventArgs> StatusAdded = new(nameof(StatusAdded));
        internal static readonly GameCallbackChannel<StatusChangedEventArgs> StatusRefreshed = new(nameof(StatusRefreshed));
        internal static readonly GameCallbackChannel<StatusChangedEventArgs> StatusRemoved = new(nameof(StatusRemoved));
        internal static readonly GameCallbackChannel<PlayerStateChangedEventArgs> PlayerStateChanged = new(nameof(PlayerStateChanged));
        internal static readonly GameCallbackChannel<PlayerEventArgs> PlayerDied = new(nameof(PlayerDied));
        internal static readonly GameCallbackChannel<PlayerEventArgs> PlayerRevived = new(nameof(PlayerRevived));
        internal static readonly GameCallbackChannel<EnemyStateChangedEventArgs> EnemyStateChanged = new(nameof(EnemyStateChanged));
        internal static readonly GameCallbackChannel<EnemyDiedEventArgs> EnemyDied = new(nameof(EnemyDied));
        internal static readonly GameCallbackChannel<BattleWonEventArgs> BattleWon = new(nameof(BattleWon));

        // Plugins and skills
        internal static readonly GameCallbackChannel<EnhancerChangedEventArgs> EnhancerChanged = new(nameof(EnhancerChanged));
        internal static readonly GameCallbackChannel<SkillChangedEventArgs> SkillChanged = new(nameof(SkillChanged));
    }
}
