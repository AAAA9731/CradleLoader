using System;
using CradleLoader.Infra;

namespace CradleLoader.API
{
    /// <summary>
    /// 一个回调事件背后的订阅表。订阅本身就是 C# 多播委托，公开的 <c>event</c> 只把 add/remove 转到这里。
    /// 发布是<b>同步</b>的：补丁在原版调用栈里当场调用每个订阅者，负荷里的原版对象此刻一定还活着；
    /// 每个订阅者单独 try/catch，抛出的异常经 <see cref="CLAPI.Errors.Report"/> 上报，不影响其它订阅者，也不打断原版流程。
    /// 负荷只在有订阅者时才构造。内部先行订阅者（<see cref="AddEarly"/>）先于公开订阅者调用。
    /// 只能在 Unity 主线程使用，因此不加锁。
    /// </summary>
    internal sealed class GameCallbackChannel<TData> where TData : GameEventArgs
    {
        /// <summary>报错时显示的名字，构造时拼好，派发时不再分配字符串。</summary>
        readonly string label;

        // 字段式事件：add/remove 由编译器生成；只在 Unity 主线程访问，不加锁。
        event EventHandler<TData> handlers;

        // CradleLoader 自身子系统的先行订阅者，派发时先于 handlers 调用。
        event EventHandler<TData> earlyHandlers;

        /// <param name="name">诊断里显示的事件名，例如 <c>MapChanged</c>。</param>
        internal GameCallbackChannel(string name)
        {
            label = "Callback: " + name;
        }

        internal bool HasSubscribers => handlers != null || earlyHandlers != null;

        internal void Add(EventHandler<TData> handler) => handlers += handler;

        internal void Remove(EventHandler<TData> handler) => handlers -= handler;

        /// <summary>内部先行订阅：同一次派发里先于公开订阅者调用，供 CradleLoader 自身子系统先于模组更新状态（例如重建文案）。</summary>
        internal void AddEarly(EventHandler<TData> handler) => earlyHandlers += handler;

        /// <summary>当场发布一次事件；<paramref name="factory"/> 只在有订阅者时才被调用，构造失败就放弃这一次。</summary>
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

            // 先行订阅者先跑，再跑公开订阅者；两批各自在调用前取一次订阅表。
            InvokeEach(earlyHandlers, data);
            InvokeEach(handlers, data);
        }

        void InvokeEach(EventHandler<TData> current, TData data)
        {
            if (current == null)
            {
                return;
            }

            // 逐个调用而不是直接 current(null, data)：多播委托遇到第一个异常就会中断，后面的订阅者收不到。
            foreach (Delegate handler in current.GetInvocationList())
            {
                CallbackRuntime.Invoke((EventHandler<TData>)handler, null, data, label);
            }
        }
    }

    /// <summary><see cref="CLAPI.Game.Callbacks"/> 上各个静态事件背后的订阅表，供补丁直接发布。</summary>
    internal static class GameCallbackChannels
    {
        // 世界生命周期与存档
        internal static readonly GameCallbackChannel<WorldStartedEventArgs> WorldStarted = new(nameof(WorldStarted));
        internal static readonly GameCallbackChannel<WorldEndedEventArgs> WorldEnded = new(nameof(WorldEnded));
        internal static readonly GameCallbackChannel<SaveFailedEventArgs> SaveFailed = new(nameof(SaveFailed));
        internal static readonly GameCallbackChannel<SaveWrittenEventArgs> SaveWritten = new(nameof(SaveWritten));
        internal static readonly GameCallbackChannel<AutosaveCompletedEventArgs> AutosaveCompleted = new(nameof(AutosaveCompleted));

        // 语言与输入
        internal static readonly GameCallbackChannel<LocaleChangedEventArgs> LocaleChanged = new(nameof(LocaleChanged));
        internal static readonly GameCallbackChannel<ActionPressedEventArgs> ActionPressed = new(nameof(ActionPressed));
        internal static readonly GameCallbackChannel<ActionReleasedEventArgs> ActionReleased = new(nameof(ActionReleased));

        // 地图
        internal static readonly GameCallbackChannel<MapChangedEventArgs> MapChanged = new(nameof(MapChanged));
        internal static readonly GameCallbackChannel<MapEventArgs> MapClosed = new(nameof(MapClosed));
        internal static readonly GameCallbackChannel<MapEventArgs> MapActionInitialized = new(nameof(MapActionInitialized));
        internal static readonly GameCallbackChannel<MapEventArgs> MapActionClosed = new(nameof(MapActionClosed));

        // 日夜、天气、危险度
        internal static readonly GameCallbackChannel<DayNightChangedEventArgs> DayNightChanged = new(nameof(DayNightChanged));
        internal static readonly GameCallbackChannel<NightLevelChangedEventArgs> NightLevelChanged = new(nameof(NightLevelChanged));
        internal static readonly GameCallbackChannel<DangerLevelChangedEventArgs> DangerLevelChanged = new(nameof(DangerLevelChanged));
        internal static readonly GameCallbackChannel<WeatherChangedEventArgs> WeatherChanged = new(nameof(WeatherChanged));

        // 剧情事件与菜单
        internal static readonly GameCallbackChannel<StoryEventArgs> EventOpened = new(nameof(EventOpened));
        internal static readonly GameCallbackChannel<StoryEventArgs> EventClosed = new(nameof(EventClosed));
        internal static readonly GameCallbackChannel<GameMenuEventArgs> GameMenuOpened = new(nameof(GameMenuOpened));
        internal static readonly GameCallbackChannel<GameMenuEventArgs> GameMenuClosed = new(nameof(GameMenuClosed));

        // 物品、存储与货币
        internal static readonly GameCallbackChannel<ItemObtainedEventArgs> ItemObtained = new(nameof(ItemObtained));
        internal static readonly GameCallbackChannel<DropCreatedEventArgs> DropCreated = new(nameof(DropCreated));
        internal static readonly GameCallbackChannel<InventoryChangedEventArgs> ItemAdded = new(nameof(ItemAdded));
        internal static readonly GameCallbackChannel<InventoryChangedEventArgs> ItemRemoved = new(nameof(ItemRemoved));
        internal static readonly GameCallbackChannel<ItemsTransferredEventArgs> ItemsTransferred = new(nameof(ItemsTransferred));
        internal static readonly GameCallbackChannel<StorageClearedEventArgs> StorageCleared = new(nameof(StorageCleared));
        internal static readonly GameCallbackChannel<ItemUsedEventArgs> ItemUsed = new(nameof(ItemUsed));
        internal static readonly GameCallbackChannel<MoneyChangedEventArgs> MoneyChanged = new(nameof(MoneyChanged));

        // 任务与剧情旗标
        internal static readonly GameCallbackChannel<QuestChangedEventArgs> QuestStarted = new(nameof(QuestStarted));
        internal static readonly GameCallbackChannel<QuestChangedEventArgs> QuestUpdated = new(nameof(QuestUpdated));
        internal static readonly GameCallbackChannel<QuestChangedEventArgs> QuestCompleted = new(nameof(QuestCompleted));
        internal static readonly GameCallbackChannel<QuestRemovedEventArgs> QuestRemoved = new(nameof(QuestRemoved));
        internal static readonly GameCallbackChannel<FocusedQuestChangedEventArgs> FocusedQuestChanged = new(nameof(FocusedQuestChanged));
        internal static readonly GameCallbackChannel<StoryFlagChangedEventArgs> StoryFlagChanged = new(nameof(StoryFlagChanged));

        // 音频
        internal static readonly GameCallbackChannel<BgmChangedEventArgs> BgmChanged = new(nameof(BgmChanged));
        internal static readonly GameCallbackChannel<BgmPlaybackChangedEventArgs> BgmPlaybackChanged = new(nameof(BgmPlaybackChanged));
        internal static readonly GameCallbackChannel<SoundPlayedEventArgs> SoundPlayed = new(nameof(SoundPlayed));
        internal static readonly GameCallbackChannel<VolumeChangedEventArgs> VolumeChanged = new(nameof(VolumeChanged));

        // 角色与战斗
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

        // 插件与技能
        internal static readonly GameCallbackChannel<EnhancerChangedEventArgs> EnhancerChanged = new(nameof(EnhancerChanged));
        internal static readonly GameCallbackChannel<SkillChangedEventArgs> SkillChanged = new(nameof(SkillChanged));
    }
}
