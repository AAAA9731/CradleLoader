namespace CradleLoader.API
{
    /// <summary>
    /// 当前事件的记账；由 EV 补丁推送状态而非轮询，补丁未生效时 <see cref="Current"/> 恒为 null。
    /// </summary>
    internal static class GameEventRuntime
    {
        static string currentKey;

        /// <summary>当前正在执行的事件实例；没有事件在跑时为 <c>null</c>。</summary>
        internal static GameEvent Current
        {
            get
            {
                if (string.IsNullOrEmpty(currentKey))
                {
                    return null;
                }

                GameEvent current = GameEvent.Wrap(currentKey);
                return current != null && current.IsRunning ? current : null;
            }
        }

        /// <summary>由 listenerOpen 补丁调用：事件已通过开场检查、即将开始运行（只在真正开始时才算打开，仅入栈不算）。</summary>
        internal static void OnOpened(string eventKey)
        {
            if (string.IsNullOrEmpty(eventKey))
            {
                return;
            }

            currentKey = eventKey;

            GameEvent opened = GameEvent.Wrap(eventKey);
            if (opened == null)
            {
                return;
            }

            GameCallbackChannels.EventOpened.Publish(null, () => new EventOpenedCallbackData(opened));
        }

        /// <summary>由事件补丁调用：当前事件结束了。</summary>
        internal static void OnClosed(bool completed)
        {
            string key = currentKey;
            currentKey = null;

            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            // 用 Peek 而非 Wrap：事件已结束，没必要为其新建一个立刻失效的包装器。
            GameEvent closed = GameEvent.Peek(key);
            if (closed == null)
            {
                return;
            }

            closed.closedSent = true;
            closed.closedChannel?.Publish(closed, () => new EventClosedCallbackData(closed, completed));

            // 摘订阅排在上面的 Closed 派发之后。
            GameEvent.Invalidate(key);
        }

        /// <summary>
        /// 事件从没开始就结束了：排队中被 <see cref="GameEvent.Stop"/> 移出队列，或被整队丢弃（<c>evEnd(_all)</c>，由 <see cref="GameEvent.SweepEvents"/> 补发）。
        /// 发出 <c>Closed</c>（<c>completed</c> 为假）并作废包装器。
        /// </summary>
        internal static void CloseUnstarted(GameEvent ev)
        {
            ev.closedSent = true;
            ev.closedChannel?.Publish(ev, () => new EventClosedCallbackData(ev, false));

            // 同 OnClosed：摘订阅排在 Closed 派发之后。
            GameEvent.Invalidate(ev.Key);
        }

        /// <summary>世界卸载时清账。</summary>
        internal static void Reset()
        {
            currentKey = null;
            GameEvent.InvalidateAllEvents();
        }
    }
}
