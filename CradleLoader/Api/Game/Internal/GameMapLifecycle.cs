using System;
using m2d;

namespace CradleLoader.API
{
    /// <summary>
    /// 地图生命周期：由地图补丁在游戏实际打开/关闭地图、初始化/关闭地图动作的那一刻调用，当场同步发布对应事件，
    /// 不靠每帧比对当前地图。游戏切当前地图分两步（关掉旧图时 <c>curMap</c> 先变成 <c>null</c>，打开新图时再指向新图），
    /// 这里也就如实发两次 <c>MapChanged</c>。
    /// </summary>
    internal static class GameMapLifecycle
    {
        /// <summary>
        /// 当前地图换了的那一刻同步调用，参数是 (旧的当前地图, 新的当前地图)，任一侧都可能为 <c>null</c>。
        /// 供 CradleLoader 自身子系统（Drawing 的地图 Surface 等）在公开的 <c>MapChanged</c> 之前跟上。
        /// </summary>
        internal static event Action<Map2d, Map2d> CurrentMapChanged;

        static Map2d current;

        /// <summary>这张地图此刻是不是游戏的当前地图。</summary>
        internal static bool IsCurrent(Map2d map) => map != null && ReferenceEquals(map.M2D?.curMap, map);

        /// <summary><c>Map2d.open</c> 以 NORMAL 模式打开完成：这张图成了当前地图。</summary>
        internal static void Opened(Map2d map)
        {
            if (IsCurrent(map))
            {
                SetCurrent(map);
            }
        }

        /// <summary><c>Map2d.close()</c> 跑完：发 <c>MapClosed</c>；关的是当前地图时，当前地图变成 <c>null</c>。</summary>
        internal static void Closed(Map2d map, bool wasCurrent)
        {
            GameCallbackChannels.MapClosed.Publish(() => new MapEventArgs(map));

            if (wasCurrent && !IsCurrent(map))
            {
                SetCurrent(null);
            }
        }

        /// <summary><c>NelM2DBase.mapActionInitted</c>：当前地图的动作逻辑初始化完成（打开后一次，贴图集重建后会再来一次）。</summary>
        internal static void ActionInitialized(Map2d map)
            => GameCallbackChannels.MapActionInitialized.Publish(() => new MapEventArgs(map));

        /// <summary><c>NelM2DBase.mapActionClosed</c>：当前地图的动作逻辑关闭（关图时、贴图集重建时）。</summary>
        internal static void ActionClosed(Map2d map)
            => GameCallbackChannels.MapActionClosed.Publish(() => new MapEventArgs(map));

        static void SetCurrent(Map2d next)
        {
            Map2d previous = current;
            if (ReferenceEquals(previous, next))
            {
                return;
            }

            current = next;
            NotifyCurrentMapChanged(previous, next);
            GameCallbackChannels.MapChanged.Publish(() => new MapChangedEventArgs(previous, next));
        }

        static void NotifyCurrentMapChanged(Map2d previous, Map2d next)
        {
            Action<Map2d, Map2d> handlers = CurrentMapChanged;
            if (handlers == null)
            {
                return;
            }

            // 逐个调用：一个子系统抛异常不该让后面的跟不上切图。
            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<Map2d, Map2d>)handler)(previous, next);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "CurrentMapChanged hook");
                }
            }
        }
    }
}
