using CradleLoader.Pevt.Runtime;
using nel;

namespace CradleLoader.Event.Game
{
    /// <summary>
    /// 任务进度的游戏侧适配器，走 <see cref="CLAPI.Game.Quests"/>。
    /// 两种移除只差原版 <c>QuestTracker.remove</c> 的第二个参数，因此这里分成两个方法而不是一个带布尔的入口。
    /// </summary>
    internal sealed class PevtGameQuest : IPevtQuest
    {
        /// <summary>不在追踪列表里，也不在已完成列表里。</summary>
        public const int StatusNotStarted = -1;

        /// <summary>已完成。其余非负返回值是当前阶段号。</summary>
        public const int StatusFinished = -2;

        public bool Resolve(string questId) => CLAPI.Game.Quests.Find(questId) != null;

        /// <summary>
        /// 规范化任务状态：<see cref="StatusNotStarted"/> 未接取，<see cref="StatusFinished"/> 已完成，其余为当前阶段号。
        /// 阶段号原样透出而不重新编号，脚本里的 <c>@quest_set</c> 与 <c>@quest_status</c> 因此用的是同一套数值。
        /// </summary>
        public int GetStatus(string questId)
        {
            RequireQuest(questId);
            QuestTracker.QuestProgress progress = CLAPI.Game.Quests.GetProgress(questId);
            if (progress == null)
                return StatusNotStarted;

            // 只在已完成列表里（进行中列表查不到）才算已完成。
            bool finished = CLAPI.Game.Quests.Tracker.getProgress(questId, false) < 0;
            return finished ? StatusFinished : progress.phase;
        }

        /// <summary>设置任务阶段。走原版正常更新通道，因此该弹的任务变化提示照旧弹。</summary>
        public void SetStep(string questId, int step)
        {
            RequireQuest(questId);
            CLAPI.Game.Quests.Tracker.updateQuest(questId, step, false, false, false, true, true);
        }

        /// <summary>
        /// 完成任务：把阶段推到终点（<c>end_phase</c>），原版会把它移进已完成列表并照常弹完成提示。
        /// 还没接取的任务先静默接取再推到终点，否则原版不会为它建进度行。
        /// </summary>
        public void Finish(string questId)
        {
            QuestTracker.Quest quest = RequireQuest(questId);
            QuestTracker tracker = CLAPI.Game.Quests.Tracker;
            if (CLAPI.Game.Quests.GetProgress(questId) == null)
            {
                tracker.updateQuest(questId, 0, hidden: true);
            }

            tracker.updateQuest(questId, quest.end_phase);
        }

        /// <summary>原版 <c>QuestTracker.remove(key, false)</c>：只从进行中列表删，已完成列表不动——放弃或撤销误接的任务用这个。</summary>
        public void Remove(string questId)
        {
            RequireQuest(questId);
            CLAPI.Game.Quests.Remove(questId, alsoFinished: false);
        }

        private static QuestTracker.Quest RequireQuest(string questId)
        {
            QuestTracker.Quest quest = CLAPI.Game.Quests.Find(questId);
            if (quest == null)
            {
                throw new PevtRoutineFailureException("PEVTR4001",
                    $"任务 `{questId}` 在本版本里不存在。");
            }

            return quest;
        }
    }
}
