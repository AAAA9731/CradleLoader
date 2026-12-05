using System;
using System.Collections.Generic;
using System.Threading;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 施法专属的同步上下文。作者 <c>await</c> 的续体排进这里的队列，由 Tick 在主线程逐个执行，作者无需自己切回主线程。
    /// 每个施法实例一个，续体队列互不影响。
    /// </summary>
    internal sealed class MagicSynchronizationContext : SynchronizationContext
    {
        /// <summary>每个 Tick 最多执行 4096 个续体，防止续体不断排新续体时卡死主线程。</summary>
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
        /// 主线程上直接执行；其它线程上抛 <see cref="NotSupportedException"/>，阻塞等待主线程会死锁。
        /// 作者在后台线程回主线程请用 <c>await</c>。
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
        /// 执行排队的续体，返回执行条数。续体新排的续体在本次 Drain 里继续执行，直到队列空或用尽 <c>DrainBudget</c>；
        /// 剩下的留到下一个 Tick。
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
                    // 续体异常一般被 async 状态机收进根 Task。能漏到这里的（如 async void）只记录，不中断 Drain 循环。
                    onError?.Invoke(ex);
                }
            }

            return executed;
        }

        /// <summary>丢弃全部排队续体。只在实例释放时调用。</summary>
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
