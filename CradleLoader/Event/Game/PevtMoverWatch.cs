using System;

namespace CradleLoader.Event.Game
{
    /// <summary>
    /// 当前地图上的 mover 少了：被移出地图、被销毁，或者整张图关掉了。由补丁在游戏里发生的那一刻排进回调队列，
    /// 派发时通知订阅者；同一批里连着发生多次只通知一次。没有订阅者时什么都不做。
    /// </summary>
    internal static class PevtMoverWatch
    {
        private static bool _queued;

        internal static event Action MoversRemoved;

        internal static void Notify()
        {
            if (MoversRemoved == null || _queued)
                return;

            _queued = true;
            CradleLoader.Infra.CallbackRuntime.Enqueue(Raise);
        }

        private static void Raise()
        {
            _queued = false;
            Action handlers = MoversRemoved;
            if (handlers == null)
                return;

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                CLAPI.Errors.Guard(
                    () => ((Action)handler)(),
                    "CradleLoader.Event mover removal",
                    typeof(PevtMoverWatch).Assembly);
            }
        }
    }
}
