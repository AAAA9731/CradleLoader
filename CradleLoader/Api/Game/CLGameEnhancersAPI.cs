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
            /// 游戏内插件（原版 <c>ENHA.Enhancer</c>）：目录查找、槽位，以及获得/移除/启用这几个要绕坑的写操作。
            /// 插件定义在资源加载时建一次，新游戏/读档不重建；"获得"看强化品存储里有没有对应物品，"启用"看那件物品的 grade。
            /// 状态变化（不论谁改的）发 <see cref="Callbacks.EnhancerChanged"/>。
            /// </summary>
            public static class Enhancers
            {
                /// <summary>贵重品存储里代表"插件槽位"的物品 key；总槽位就是它的持有数量。</summary>
                const string SlotItemKey = "enhancer_slot";

                /// <summary>按稳定键名取得插件定义；当前游戏版本没有该插件、或目录还没读进来时返回 <c>null</c>。</summary>
                public static ENHA.Enhancer Find(string enhancerKey)
                    => string.IsNullOrEmpty(enhancerKey) || ENHA.AEh == null ? null : ENHA.Get(enhancerKey);

                /// <summary>取得当前游戏版本定义的全部插件，保持原版 <c>ENHA.AEh</c> 的定义顺序；目录还没初始化时返回空列表。</summary>
                public static IReadOnlyList<ENHA.Enhancer> GetAll()
                {
                    List<ENHA.Enhancer> definitions = ENHA.AEh;
                    return definitions == null ? Array.Empty<ENHA.Enhancer>() : definitions.ToArray();
                }

                /// <summary>插件关联的物品定义（key 为 <c>Enhancer_&lt;key&gt;</c>）；没有对应物品时为 <c>null</c>。</summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> 为 <c>null</c>。</exception>
                public static NelItem GetItem(ENHA.Enhancer enhancer)
                    => Items.Find(ENHA.enhancer_item_header + Require(enhancer).key);

                /// <summary>
                /// 当前存档可用于启用插件的总槽位，也就是贵重品存储里 <c>enhancer_slot</c> 的持有数量；存档未加载时为 0。
                /// 刻意重算而不是读原版的 <c>ENHA.max_slot</c> 缓存，那个值只在 <c>fineEnhancerStorage</c> 跑过之后才准。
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

                /// <summary>当前已启用插件占用的槽位，即所有启用项的 <c>cost</c> 之和；按存储现算。</summary>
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

                /// <summary>当前剩余槽位；等于总槽位减已用槽位，且不小于零（旧存档可能残留超额启用项）。</summary>
                public static int RemainingSlots => Math.Max(0, SlotCapacity - UsedSlots);

                /// <summary>当前存档是否已经获得该插件（关联物品在强化品存储里）；存储还没建好时为 <c>false</c>。</summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> 为 <c>null</c>。</exception>
                public static bool IsObtained(ENHA.Enhancer enhancer) => ObtainInfoOf(Require(enhancer)) != null;

                /// <summary>
                /// 当前存档是否正在启用该插件。启用状态存在 <c>ObtainInfo.top_grade</c> 的 bit 1（值 2）上，bit 0 是收藏状态，两者互不干扰。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> 为 <c>null</c>。</exception>
                public static bool IsActive(ENHA.Enhancer enhancer)
                    => ObtainInfoOf(Require(enhancer)) is { } info && IsActiveGrade(info.top_grade);

                /// <summary>
                /// 查询现在能不能启用该插件以及拒绝原因；<b>纯查询</b>，不改 grade、不改槽位、不触发任何重算。
                /// 已经启用时返回 <see cref="GameEnhancerActivationStatus.Active"/>。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> 为 <c>null</c>。</exception>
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

                    // 战斗边界期间原版 UI 禁止切换插件；这里也如实报告拒绝而不是假装可用。
                    if (EnemySummoner.isActiveBorder())
                    {
                        return GameEnhancerActivationStatus.RejectedByState;
                    }

                    return enhancer.cost <= RemainingSlots
                        ? GameEnhancerActivationStatus.Inactive
                        : GameEnhancerActivationStatus.NotEnoughSlots;
                }

                /// <summary>
                /// 获得该插件：走原版 <c>NelItemManager.getItem</c>（会记 obtain_count、选对仓库），而不是直接往存储里加。
                /// 已经拥有、或世界还没建好时返回 <c>false</c>。<paramref name="notify"/> 只控制是否显示原版获得通知。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> 为 <c>null</c>。</exception>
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
                /// 移除该插件：若正在启用，先停用并重算，再只从强化品存储里移除（不走会遍历全部仓库的 <c>reduceItem</c>）。
                /// 返回状态是否实际发生了变化；没有拥有、或世界还没建好时返回 <c>false</c>。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> 为 <c>null</c>。</exception>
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
                        // 停用没成功就不往下走，避免留下"已移除但属性还按启用算"的半状态。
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
                /// 启用或停用该插件，返回这次操作的确定结果：成功启用得到 <see cref="GameEnhancerActivationStatus.Active"/>，
                /// 成功停用得到 <see cref="GameEnhancerActivationStatus.Inactive"/>；已经是目标状态时同样返回该状态；被拒绝时返回具体原因。
                /// 启用时检查所有权、槽位与原版限制，并始终保留收藏 bit；写完跑原版重算，重算完才发 <see cref="Callbacks.EnhancerChanged"/>。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="enhancer"/> 为 <c>null</c>。</exception>
                public static GameEnhancerActivationStatus SetActive(ENHA.Enhancer enhancer, bool active)
                {
                    GameEnhancerActivationStatus status = GetActivationStatus(enhancer);
                    if (active && status != GameEnhancerActivationStatus.Inactive)
                    {
                        // Inactive 是唯一"可以启用"的起点；其余（已启用/未获得/槽位不足/状态拒绝/存储未就绪）原样返回。
                        return status;
                    }

                    if (!active)
                    {
                        if (status != GameEnhancerActivationStatus.Active)
                        {
                            return status;
                        }

                        // 停用同样受原版"战斗边界不可改动"的限制；已启用时上面的查询会短路返回 Active，查不到这一条。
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

                /// <summary>启用状态是 grade 的 bit 1（值 2）；bit 0 是收藏，读取时必须屏蔽掉。</summary>
                static bool IsActiveGrade(int grade) => (grade & 2) == 2;

                /// <summary>取插件在强化品存储里的记录；没有获得或存储未就绪时为 <c>null</c>。</summary>
                static ItemStorage.ObtainInfo ObtainInfoOf(ENHA.Enhancer enhancer)
                {
                    ItemStorage storage = GameBinding.EnhancerStorage;
                    NelItem item = Items.Find(ENHA.enhancer_item_header + enhancer.key);
                    return storage == null || item == null ? null : storage.getInfo(item);
                }

                /// <summary>写入启用位，收藏位原样带过去（两者共用同一个 grade 值）。</summary>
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
                /// 状态写入后的原版重算：<c>fineEnhancerStorage</c> 修正超出槽位的非法启用项并重建 <c>enhancer_bits</c>，
                /// <c>resetSkillConnectionWhole</c> 让属性/技能连接跟上。存储还没建好时返回 <c>false</c>。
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
