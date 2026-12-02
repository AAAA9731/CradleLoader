using System;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// 插件状态的比对与回调发布。所有变化来源共用这里的同一套比对，保证"恰好发一次"：
    /// 原版改 grade、增删强化品的方法退出时由 <see cref="EnhancerStateWatch"/> 比对，
    /// CradleLoader 自己写完后也立即调 <see cref="PublishFor"/>；比对后同步快照，同一次变化不会发第二遍。
    /// 新游戏/读档整体重建期间只记录不发布，存档初值不算玩家操作。
    /// </summary>
    internal static class GameEnhancerRuntime
    {
        /// <summary>CradleLoader 自己改完状态后调用。</summary>
        internal static void PublishFor(GameEnhancer enhancer) => Observe(enhancer, !GameStateWatch.Rebuilding);

        /// <summary>把当前状态与快照比较，<paramref name="publish"/> 为 <c>true</c> 时按固定顺序入队回调；最后同步快照。</summary>
        internal static void Observe(GameEnhancer enhancer, bool publish)
        {
            if (enhancer == null || !enhancer.IsValid)
            {
                return;
            }

            bool obtained;
            bool active;
            try
            {
                obtained = enhancer.IsObtained;
                active = enhancer.IsActive;
            }
            catch (Exception)
            {
                return;
            }

            bool previousObtained = enhancer.LastObtained;
            bool previousActive = enhancer.LastActive;
            if (obtained == previousObtained && active == previousActive)
            {
                return;
            }

            // 先更新快照再发布：订阅者可能同步回调进来再读一次状态,不能让它看到旧快照。
            enhancer.CaptureBaseline(obtained, active);
            if (!publish)
            {
                return;
            }

            // 顺序固定：获得并启用是"先获得后启用"；启用中被移除是"先停用后失去"。
            bool obtainedGained = obtained && !previousObtained;

            if (obtainedGained && obtained != previousObtained)
            {
                PublishObtained(enhancer, previousObtained, obtained);
            }

            if (active != previousActive)
            {
                PublishActive(enhancer, previousActive, active);
            }

            if (!obtainedGained && obtained != previousObtained)
            {
                PublishObtained(enhancer, previousObtained, obtained);
            }
        }

        static void PublishObtained(GameEnhancer enhancer, bool previous, bool current)
            => enhancer.obtainedChangedChannel?.Publish(enhancer, () => new EnhancerObtainedChangedCallbackData(enhancer, previous, current));

        static void PublishActive(GameEnhancer enhancer, bool previous, bool current)
            => enhancer.activeChangedChannel?.Publish(enhancer, () => new EnhancerActiveChangedCallbackData(enhancer, previous, current));

        /// <summary>
        /// 状态写入后的原版重算：<c>fineEnhancerStorage</c> 会修正超出槽位的非法启用项并重建
        /// <c>enhancer_bits</c>，<c>resetSkillConnectionWhole</c> 让属性/技能连接跟上。
        /// 两者都要跑完，回调才允许入队。
        /// </summary>
        internal static bool Recalculate()
        {
            try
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
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "GameEnhancer.Recalculate");
                return false;
            }
        }
    }
}
