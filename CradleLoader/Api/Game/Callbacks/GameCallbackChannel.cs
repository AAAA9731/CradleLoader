using System;
using CradleLoader.Infra;

namespace CradleLoader.API
{
    /// <summary>让实例失效时能统一清空挂在它上面的全部订阅表，而不必关心每张表的负荷类型。</summary>
    internal interface IGameCallbackChannel
    {
        void Clear();
    }

    /// <summary>
    /// 一个回调事件背后的订阅表。订阅本身就是 C# 多播委托，公开的 <c>event</c> 只把 add/remove 转到这里。
    /// 发布时只在有订阅者时才构造负荷，并经 <see cref="CallbackRuntime"/> 入队，延迟到 CradleLoader 的每帧泵里派发，
    /// 避免在 Harmony 补丁中间同步触发下游代码。派发时读取那一刻的订阅者：发布之后、派发之前退订的处理函数不会再被调用。
    /// 内部先行订阅者（<see cref="AddEarly"/>）在同一次派发里先于公开订阅者调用。
    /// 只能在 Unity 主线程使用：发布、订阅、退订都在主线程进行，因此不加锁。
    /// </summary>
    internal sealed class GameCallbackChannel<TData> : IGameCallbackChannel where TData : GameCallbackData
    {
        readonly string name;

        /// <summary>传给 <see cref="CallbackRuntime.Invoke"/> 的面包屑/报错名，构造时拼好，派发时不再分配字符串。</summary>
        readonly string label;

        // 字段式事件：add/remove 由编译器生成；只在 Unity 主线程访问，不加锁。
        event EventHandler<TData> handlers;

        // CradleLoader 自身子系统的先行订阅者，派发时先于 handlers 调用。
        event EventHandler<TData> earlyHandlers;

        /// <param name="name">诊断里显示的事件名，例如 <c>MapOpened</c>、<c>GameMap.Closed</c>。</param>
        internal GameCallbackChannel(string name)
        {
            this.name = name;
            label = "Callback: " + name;
        }

        internal bool HasSubscribers => handlers != null || earlyHandlers != null;

        internal void Add(EventHandler<TData> handler) => handlers += handler;

        internal void Remove(EventHandler<TData> handler) => handlers -= handler;

        /// <summary>内部先行订阅：同一次派发里先于公开订阅者调用，供 CradleLoader 自身子系统先于模组更新状态（例如重建文案）。</summary>
        internal void AddEarly(EventHandler<TData> handler) => earlyHandlers += handler;

        /// <summary>摘掉全部订阅者（包括先行订阅者）；实例失效时调用。</summary>
        public void Clear()
        {
            handlers = null;
            earlyHandlers = null;
        }

        /// <summary>发布一次事件；<paramref name="factory"/> 只在有订阅者时才被调用，构造失败就放弃这一次。</summary>
        /// <param name="sender">实例事件传实例本身，全局静态事件传 <c>null</c>。</param>
        internal void Publish(object sender, Func<TData> factory)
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
                CLAPI.Errors.Report(ex, $"Building callback payload for {name}", typeof(GameCallbackChannel<TData>).Assembly);
                return;
            }

            if (data == null)
            {
                return;
            }

            CallbackRuntime.Enqueue(() => Dispatch(sender, data));
        }

        void Dispatch(object sender, TData data)
        {
            // 先行订阅者先跑，再跑公开订阅者；两批都读取派发那一刻的订阅表。
            InvokeEach(earlyHandlers, sender, data);
            InvokeEach(handlers, sender, data);
        }

        void InvokeEach(EventHandler<TData> current, object sender, TData data)
        {
            if (current == null)
            {
                return;
            }

            // 逐个调用而不是直接 current(sender, data)：多播委托遇到第一个异常就会中断，后面的订阅者收不到。
            foreach (Delegate handler in current.GetInvocationList())
            {
                CallbackRuntime.Invoke((EventHandler<TData>)handler, sender, data, name, label);
            }
        }
    }

    /// <summary><see cref="CLAPI.Game.Callbacks"/> 上各个全局静态事件背后的订阅表，供发布方直接调用。</summary>
    internal static class GameCallbackChannels
    {
        internal static readonly GameCallbackChannel<GameSceneStartedCallbackData> GameSceneStarted = new(nameof(GameSceneStarted));
        internal static readonly GameCallbackChannel<NewGameStartedCallbackData> NewGameStarted = new(nameof(NewGameStarted));
        internal static readonly GameCallbackChannel<SaveLoadedCallbackData> SaveLoaded = new(nameof(SaveLoaded));
        internal static readonly GameCallbackChannel<SaveFailedCallbackData> SaveFailed = new(nameof(SaveFailed));
        internal static readonly GameCallbackChannel<SaveSerializedCallbackData> SaveSerialized = new(nameof(SaveSerialized));
        internal static readonly GameCallbackChannel<SaveWrittenCallbackData> SaveWritten = new(nameof(SaveWritten));
        internal static readonly GameCallbackChannel<AutoSaveCompletedCallbackData> AutoSaveCompleted = new(nameof(AutoSaveCompleted));
        internal static readonly GameCallbackChannel<LocaleChangedCallbackData> LocaleChanged = new(nameof(LocaleChanged));
        internal static readonly GameCallbackChannel<ActionPressedCallbackData> ActionPressed = new(nameof(ActionPressed));
        internal static readonly GameCallbackChannel<ActionReleasedCallbackData> ActionReleased = new(nameof(ActionReleased));
        internal static readonly GameCallbackChannel<MapChangedCallbackData> MapChanged = new(nameof(MapChanged));
        internal static readonly GameCallbackChannel<MapOpenedCallbackData> MapOpened = new(nameof(MapOpened));
        internal static readonly GameCallbackChannel<DayNightChangedCallbackData> DayNightChanged = new(nameof(DayNightChanged));
        internal static readonly GameCallbackChannel<NightLevelChangedCallbackData> NightLevelChanged = new(nameof(NightLevelChanged));
        internal static readonly GameCallbackChannel<DangerLevelChangedCallbackData> DangerLevelChanged = new(nameof(DangerLevelChanged));
        internal static readonly GameCallbackChannel<WeatherChangedCallbackData> WeatherChanged = new(nameof(WeatherChanged));
        internal static readonly GameCallbackChannel<EventOpenedCallbackData> EventOpened = new(nameof(EventOpened));
        internal static readonly GameCallbackChannel<ItemObtainedCallbackData> ItemObtained = new(nameof(ItemObtained));
        internal static readonly GameCallbackChannel<DropCreatedCallbackData> DropCreated = new(nameof(DropCreated));
        internal static readonly GameCallbackChannel<MoneyChangedCallbackData> MoneyChanged = new(nameof(MoneyChanged));
        internal static readonly GameCallbackChannel<QuestChangedCallbackData> QuestStarted = new(nameof(QuestStarted));
        internal static readonly GameCallbackChannel<FocusedQuestChangedCallbackData> FocusedQuestChanged = new(nameof(FocusedQuestChanged));
        internal static readonly GameCallbackChannel<StoryFlagChangedCallbackData> StoryFlagChanged = new(nameof(StoryFlagChanged));
        internal static readonly GameCallbackChannel<GameMenuOpenedCallbackData> GameMenuOpened = new(nameof(GameMenuOpened));
        internal static readonly GameCallbackChannel<MusicChangedCallbackData> MusicChanged = new(nameof(MusicChanged));
        internal static readonly GameCallbackChannel<MusicPlaybackChangedCallbackData> MusicPlaybackChanged = new(nameof(MusicPlaybackChanged));
        internal static readonly GameCallbackChannel<SoundPlayedCallbackData> SoundPlayed = new(nameof(SoundPlayed));
        internal static readonly GameCallbackChannel<VolumeChangedCallbackData> VolumeChanged = new(nameof(VolumeChanged));
    }
}
