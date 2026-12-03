using m2d;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// 本层唯一接触游戏内部结构的地方：统一取出玩家、当前地图、背包、按键对象等根引用，
    /// 集中换版本时要改的假设。全是字段读取与空值传递，任意时刻调用都不会抛异常；还没建好时返回 <c>null</c>。
    /// </summary>
    internal static class GameBinding
    {
        /// <summary>当前地图；没有加载地图（标题画面、读档中）时返回 <c>null</c>。</summary>
        internal static Map2d CurrentMap => M2DBase.Instance?.curMap;

        /// <summary>Nel 侧的 M2D。天气、危险度、背包都挂在它下面。</summary>
        internal static NelM2DBase NelM2D => M2DBase.Instance as NelM2DBase;

        /// <summary>在场的玩家角色，不在场时为 <c>null</c>；不缓存引用是因为切图会重建玩家对象。</summary>
        internal static PR Player => CurrentMap?.getKeyPr() as PR;

        /// <summary>物品管理器：四个存储容器和掉落物都挂在它下面。</summary>
        internal static NelItemManager ItemManager => NelM2D?.IMNG;

        /// <summary>玩家主背包；没有玩家或物品管理器还没建好时返回 <c>null</c>。</summary>
        internal static ItemStorage Inventory => ItemManager?.getInventory();

        /// <summary>贵重品存储。</summary>
        internal static ItemStorage PreciousStorage => ItemManager?.StPrecious;

        /// <summary>强化品存储。</summary>
        internal static ItemStorage EnhancerStorage => ItemManager?.StEnhancer;

        /// <summary>住宅仓库。</summary>
        internal static ItemStorage HouseStorage => ItemManager?.StHouseInventory;

        /// <summary>任务追踪器。</summary>
        internal static QuestTracker Quests => NelM2D?.QUEST;

        /// <summary>当前的游戏内菜单对象；菜单没建好时返回 <c>null</c>。</summary>
        internal static nel.gm.UiGameMenu Menu => NelM2D?.GM;

        /// <summary>日夜/天气/危险度控制器。</summary>
        internal static NightController Night => NelM2D?.NightCon;

        /// <summary>当前生效的按键映射对象；每个动作的输入状态记成一个 float（语义见 <see cref="InputBinding"/>）。</summary>
        internal static XX.KEY KeyAssign => XX.IN.getCurrentKeyAssignObject();
    }
}
