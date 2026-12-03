using System;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// 一个任务。实例代表任务定义本身而非追踪列表中的一行，移出追踪列表后实例仍有效，
    /// 只是 <see cref="GetProgress"/> 会返回 <c>null</c>。
    /// </summary>
    public sealed class GameQuest : GameInstance<string>
    {
        // ── 事件（处理函数的 sender 是这个实例）────────────────────────────────

        internal GameCallbackChannel<QuestChangedEventArgs> updatedChannel;

        /// <summary>该任务实例的阶段实际变化后触发，覆盖原版所有改阶段的路径；收集物不够时原版会把阶段往回调，这时也会触发。</summary>
        public event EventHandler<QuestChangedEventArgs> Updated
        {
            add => Subscribe(ref updatedChannel, value, "GameQuest.Updated");
            remove => updatedChannel?.Remove(value);
        }

        internal GameCallbackChannel<QuestChangedEventArgs> completedChannel;

        /// <summary>该任务实例首次进入完成状态后触发。</summary>
        public event EventHandler<QuestChangedEventArgs> Completed
        {
            add => Subscribe(ref completedChannel, value, "GameQuest.Completed");
            remove => completedChannel?.Remove(value);
        }

        internal GameCallbackChannel<QuestRemovedEventArgs> removedChannel;

        /// <summary>该任务实例从追踪列表移除后触发。</summary>
        public event EventHandler<QuestRemovedEventArgs> Removed
        {
            add => Subscribe(ref removedChannel, value, "GameQuest.Removed");
            remove => removedChannel?.Remove(value);
        }

        // 键是任务名字符串，按值比较。
        static readonly InstanceTable<string, GameQuest> Table = new(StringComparer.Ordinal);

        GameQuest(string key) : base(key)
        {
        }

        internal static GameQuest Wrap(string questKey)
            => string.IsNullOrEmpty(questKey) ? null : Table.Get(questKey, static k => new GameQuest(k));

        internal static void InvalidateAllQuests() => Table.InvalidateAll();

        /// <summary>按 key 解析；本版本没有这个任务（或任务系统还没建好）时返回 <c>null</c>。</summary>
        internal static GameQuest Resolve(string questKey)
        {
            QuestTracker tracker = GameBinding.Quests;
            if (string.IsNullOrEmpty(questKey) || tracker == null)
            {
                return null;
            }

            // no_error: true——"本版本有没有这个任务"是调用方的正常分支。
            bool exists = GameCall.Read(() => tracker.Get(questKey, true) != null, false, "Game.Quests.Find");
            return exists ? Wrap(questKey) : null;
        }

        private protected override bool IsNativeAlive => GameBinding.Quests != null;

        private protected override string Describe() => $"GameQuest({native})";

        /// <summary>获取该任务的稳定键名。</summary>
        public string Key => native;

        /// <summary>
        /// 获取该任务当前的追踪进度；不在追踪列表里（或只在已完成列表里而
        /// <paramref name="includeFinished"/> 为假）时返回 <c>null</c>。
        /// </summary>
        public GameQuestProgress GetProgress(bool includeFinished = true) => Read(key =>
        {
            QuestTracker tracker = GameBinding.Quests;
            int phase = tracker.getProgress(key, includeFinished);
            if (phase < 0)
            {
                return null;
            }

            // 游戏没有直接的 "finished?" 查询，用"只在含已完成时查得到"间接判断。
            bool finished = includeFinished && tracker.getProgress(key, false) < 0;
            return new GameQuestProgress(this, phase, finished);
        });

        /// <summary>更新该任务的阶段与提示选项。</summary>
        public void Update(int phase, QuestUpdateOptions options = default)
            => Act(key => GameBinding.Quests.updateQuest(key, phase, options.Hidden, options.FillTargetItem, options.SetFocus, true, true));

        /// <summary>把该任务从追踪列表移除。<paramref name="considerFinished"/> 为真时按"已完成"处理。</summary>
        public void Remove(bool considerFinished = true) => Act(key => GameBinding.Quests.remove(key, considerFinished));

        /// <summary>把该任务设置为当前重点追踪任务。</summary>
        public void SetFocused() => Act(key =>
        {
            QuestTracker tracker = GameBinding.Quests;
            QuestTracker.Quest quest = tracker.Get(key, true);
            QuestTracker.QuestProgress progress = quest == null ? null : tracker.getProgressObject(quest, true);
            if (progress != null)
            {
                tracker.setFocusedQuest(progress);
            }
        });

        /// <summary>判断指定物品是否是该任务的收集目标。</summary>
        public bool IsTargetItem(GameItem item, int grade = 0)
            // 游戏只有"是不是任一任务的目标"的查询，故先确认本任务在追踪列表里再问，
            // 避免已交掉的任务因别的任务收同种材料而误判为 true。
            => Read(key => item != null
                           && GameBinding.Quests.getProgress(key, false) >= 0
                           && GameBinding.Quests.isQuestTargetItem(item.RawNative, grade));

        /// <summary>由任务补丁调用，发布"阶段变化 / 完成 / 移除"三条实例回调。</summary>
        internal static void PublishUpdated(GameQuest quest, int previousPhase, int currentPhase, bool completed)
        {
            if (quest == null)
            {
                return;
            }

            quest.updatedChannel?.Publish(quest, () => new QuestChangedEventArgs(quest, previousPhase, currentPhase));

            if (completed)
            {
                quest.completedChannel?.Publish(quest, () => new QuestChangedEventArgs(quest, previousPhase, currentPhase));
            }
        }

        internal static void PublishRemoved(GameQuest quest, bool consideredFinished)
        {
            if (quest == null)
            {
                return;
            }

            quest.removedChannel?.Publish(quest, () => new QuestRemovedEventArgs(quest, consideredFinished));
        }
    }
}
