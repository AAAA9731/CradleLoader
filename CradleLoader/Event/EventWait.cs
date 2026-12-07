using evt;

namespace CradleLoader.Events
{
    /// <summary>
    /// Attached to <c>EV.initWaitFn</c> when a command returns <see cref="EventCommandResult.Wait"/>: the game's event loop calls the handler again each round (the first round may be in the same frame as the first run) until the result is not Wait.
    /// </summary>
    internal sealed class ModCommandWait : IEventWaitListener
    {
        private readonly EventCommand command;
        private readonly string[] args;
        // Event and line number of the command, captured at construction so retry errors while waiting still point to the original line.
        private readonly string where;

        internal ModCommandWait(EventCommand command, string[] args, string where)
        {
            this.command = command;
            this.args = args;
            this.where = where;
        }

        public bool EvtWait(bool is_first = false)
        {
            // EV.initWaitFn calls once immediately with is_first=true; the command already ran in EvtRead, so just keep waiting here.
            if (is_first)
            {
                return true;
            }

            return EventCommandRegistry.Dispatch(command, args, where) == EventCommandResult.Wait;
        }
    }
}
