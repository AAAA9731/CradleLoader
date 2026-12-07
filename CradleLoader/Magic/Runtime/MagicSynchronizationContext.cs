using System;
using System.Collections.Generic;
using System.Threading;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// Per-cast synchronization context. Continuations of the author's <c>await</c> are queued here and run one by one by Tick on the main thread, so authors need not switch back to the main thread themselves.
    /// One per cast instance; continuation queues do not affect each other.
    /// </summary>
    internal sealed class MagicSynchronizationContext : SynchronizationContext
    {
        /// <summary>Runs at most 4096 continuations per Tick, so continuations that keep queuing new ones cannot freeze the main thread.</summary>
        private const int DrainBudget = 4096;

        private readonly object gate = new object();
        private readonly Queue<Work> pending = new Queue<Work>();
        private readonly int mainThreadId;

        internal MagicSynchronizationContext(int mainThreadId)
        {
            this.mainThreadId = mainThreadId;
        }

        public override void Post(SendOrPostCallback d, object state)
        {
            if (d == null)
            {
                return;
            }

            lock (gate)
            {
                pending.Enqueue(new Work(d, state));
            }
        }

        /// <summary>
        /// Runs directly on the main thread; on other threads throws <see cref="NotSupportedException"/>, because blocking on the main thread would deadlock.
        /// To return to the main thread from a background thread, use <c>await</c>.
        /// </summary>
        public override void Send(SendOrPostCallback d, object state)
        {
            if (Thread.CurrentThread.ManagedThreadId == mainThreadId)
            {
                d?.Invoke(state);
                return;
            }

            throw new NotSupportedException(
                "A blocking Send() onto the CradleLoader magic context would deadlock the game thread; await instead.");
        }

        public override SynchronizationContext CreateCopy() => this;

        /// <summary>
        /// Runs queued continuations and returns how many ran. Continuations queued by them keep running in this Drain until the queue is empty or <c>DrainBudget</c> is used up;
        /// the rest wait for the next Tick.
        /// </summary>
        internal int Drain(Action<Exception> onError)
        {
            int executed = 0;

            while (executed < DrainBudget)
            {
                Work work;
                lock (gate)
                {
                    if (pending.Count == 0)
                    {
                        break;
                    }

                    work = pending.Dequeue();
                }

                executed++;
                try
                {
                    work.Callback(work.State);
                }
                catch (Exception ex)
                {
                    // Continuation exceptions are normally captured into the root Task by the async state machine. Those that leak here (e.g. async void) are only logged and do not break the Drain loop.
                    onError?.Invoke(ex);
                }
            }

            return executed;
        }

        /// <summary>Drops all queued continuations. Called only when the instance is released.</summary>
        internal void Clear()
        {
            lock (gate)
            {
                pending.Clear();
            }
        }

        private readonly struct Work
        {
            internal Work(SendOrPostCallback callback, object state)
            {
                Callback = callback;
                State = state;
            }

            internal SendOrPostCallback Callback { get; }

            internal object State { get; }
        }
    }
}
