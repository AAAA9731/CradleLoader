using evt;

namespace CradleLoader.Events
{
    /// <summary>
    /// 命令返回 <see cref="EventCommandResult.Wait"/> 时挂到 <c>EV.initWaitFn</c> 上：原版事件循环每轮再调一次处理器（第一轮可能和首次执行在同一帧），直到结果不是 Wait。
    /// </summary>
    internal sealed class ModCommandWait : IEventWaitListener
    {
        private readonly EventCommand command;
        private readonly string[] args;
        // 命令所在的事件和行号，在构造时记下：等待中的重试报错时还能指到原来那一行。
        private readonly string where;

        internal ModCommandWait(EventCommand command, string[] args, string where)
        {
            this.command = command;
            this.args = args;
            this.where = where;
        }

        public bool EvtWait(bool is_first = false)
        {
            // EV.initWaitFn 会立即以 is_first=true 调用一次，此时命令已在 EvtRead 里执行过，这里直接保持等待。
            if (is_first)
            {
                return true;
            }

            return EventCommandRegistry.Dispatch(command, args, where) == EventCommandResult.Wait;
        }
    }
}
