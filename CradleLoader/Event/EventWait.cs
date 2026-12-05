using evt;

namespace CradleLoader.Events
{
    /// <summary>
    /// 命令返回 <see cref="EventCommandResult.Wait"/> 时挂到 <c>EV.initWaitFn</c> 上：每帧再调一次处理器，直到结果不是 Wait。
    /// </summary>
    internal sealed class ModCommandWait : IEventWaitListener
    {
        private readonly EventCommand command;
        private readonly string[] args;

        internal ModCommandWait(EventCommand command, string[] args)
        {
            this.command = command;
            this.args = args;
        }

        public bool EvtWait(bool is_first = false)
        {
            // EV.initWaitFn 会立即以 is_first=true 调用一次，此时命令已在 EvtRead 里执行过，这里直接保持等待。
            if (is_first)
            {
                return true;
            }

            return EventCommandRegistry.Dispatch(command, args) == EventCommandResult.Wait;
        }
    }
}
