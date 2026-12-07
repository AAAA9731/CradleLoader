using System;
using System.Collections.Concurrent;

namespace CradleLoader.Res.Runtime
{
    /// <summary>Queues actions from the finalizer thread to run on the main thread (for leases collected without being released). Only the main thread dequeues, so a <see cref="ConcurrentQueue{T}"/> is enough.</summary>
    internal static class MainThreadDispatcher
    {
        private static readonly ConcurrentQueue<Action> queue = new ConcurrentQueue<Action>();

        /// <summary>Callable from any thread; queues an action for the next main-thread Drain.</summary>
        internal static void Enqueue(Action action)
        {
            if (action == null)
            {
                return;
            }

            queue.Enqueue(action);
        }

        /// <summary>Only <see cref="ResPump"/> calls this, from main-thread <c>Update()</c>.</summary>
        internal static void Drain()
        {
            // At most 4096 per frame, so actions that queue new actions cannot loop forever.
            int budget = 4096;
            while (budget-- > 0 && queue.TryDequeue(out Action action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "running an action from the main-thread dispatch queue");
                }
            }
        }
    }
}
