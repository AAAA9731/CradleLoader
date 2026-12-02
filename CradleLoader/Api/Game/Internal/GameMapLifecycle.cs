using System;
using m2d;

namespace CradleLoader.API
{
    /// <summary>
    /// 地图生命周期：由地图补丁在游戏实际打开/关闭地图、初始化/关闭地图动作的那一刻调用，当场发布对应事件，
    /// 不靠每帧比对当前地图。游戏切当前地图分两步（关掉旧图时 <c>curMap</c> 先变成 <c>null</c>，打开新图时再指向新图），
    /// 这里也就如实发两次 <c>MapChanged</c>。
    /// </summary>
    internal static class GameMapLifecycle
    {
        /// <summary>
        /// 当前地图换了的那一刻同步调用，参数是 (旧的当前地图, 新的当前地图)，任一侧都可能为 <c>null</c>。
        /// 供 CradleLoader 自身子系统（Drawing 的地图 Surface 等）当场跟上，不等回调派发。
        /// </summary>
        internal static event Action<Map2d, Map2d> CurrentMapChanged;

        static Map2d current;

        /// <summary>地图代数：当前地图每换一次 +1。角色包装器记下取到时的代数，代数一变整代作废（mover 是对象池复用的，只比引用会认错目标）。</summary>
        internal static int Generation { get; private set; }

        /// <summary>这张地图此刻是不是游戏的当前地图。</summary>
        internal static bool IsCurrent(Map2d map)
        {
            try
            {
                return map != null && ReferenceEquals(map.M2D?.curMap, map);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary><c>Map2d.open</c> 以 NORMAL 模式打开完成：这张图成了当前地图。</summary>
        internal static void Opened(Map2d map)
        {
            try
            {
                if (IsCurrent(map))
                {
                    SetCurrent(map);
                }
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "Map opened");
            }
        }

        /// <summary><c>Map2d.close()</c> 跑完：发 <c>Closed</c> 并让这一次打开的包装器失效；关的是当前地图时，当前地图变成 <c>null</c>。</summary>
        internal static void Closed(Map2d map, bool wasCurrent)
        {
            try
            {
                GameMap closed = GameMap.Peek(map);
                if (closed != null)
                {
                    closed.closedChannel?.Publish(closed, () => new MapClosedCallbackData(closed));

                    // 地图对象会被原版复用，下次打开换新包装器。摘订阅排在上面的 Closed 派发之后。
                    GameMap.Invalidate(map);
                }

                if (wasCurrent && !IsCurrent(map))
                {
                    SetCurrent(null);
                }
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "Map closed");
            }
        }

        /// <summary><c>NelM2DBase.mapActionInitted</c>：当前地图的动作逻辑初始化完成（打开后一次，贴图集重建后会再来一次）。</summary>
        internal static void ActionInitialized(Map2d map)
        {
            try
            {
                GameMap target = GameMap.Peek(map);
                if (target == null)
                {
                    return;
                }

                // 发布本身也排进队列：打开地图时先发的 MapOpened 派发出去、处理函数订阅了这个实例的事件之后，再决定发不发。
                Infra.CallbackRuntime.Enqueue(
                    () => target.actionInitializedChannel?.Publish(target, () => new MapActionInitializedCallbackData(target)));
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "Map action initialized");
            }
        }

        /// <summary><c>NelM2DBase.mapActionClosed</c>：当前地图的动作逻辑关闭（关图时、贴图集重建时）。</summary>
        internal static void ActionClosed(Map2d map)
        {
            try
            {
                GameMap target = GameMap.Peek(map);
                target?.actionClosedChannel?.Publish(target, () => new MapActionClosedCallbackData(target));
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "Map action closed");
            }
        }

        static void SetCurrent(Map2d next)
        {
            Map2d previous = current;
            if (ReferenceEquals(previous, next))
            {
                return;
            }

            current = next;
            Generation++;

            // 整体作废旧地图的角色包装器：mover 对象池复用，仅比较引用会把复用对象误认成同一目标。
            // 玩家不在此列：PR 换图后仍是同一个对象，其包装器跨图保留（见 GamePlayer.SurvivesMapChange）。
            GameCharacter.InvalidateAll();
            GameEnemy.InvalidateAllEnemies();

            NotifyCurrentMapChanged(previous, next);

            string previousKey = SafeKey(previous);
            GameMap opened = GameMap.Wrap(next);
            GameCallbackChannels.MapChanged.Publish(null, () => new MapChangedCallbackData(previousKey, opened));
            if (opened != null)
            {
                GameCallbackChannels.MapOpened.Publish(null, () => new MapOpenedCallbackData(opened));
            }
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
                    CLAPI.Errors.Report(ex, "CurrentMapChanged hook", handler.Method?.DeclaringType?.Assembly);
                }
            }
        }

        static string SafeKey(Map2d map) => map?.key;
    }
}
