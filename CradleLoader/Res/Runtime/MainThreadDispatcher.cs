using System;
using System.Collections.Concurrent;

namespace CradleLoader.Res.Runtime
{
    /// <summary>把终结器线程上的动作排到主线程执行（租约没释放就被回收时用）。只在主线程出队，所以用 <see cref="ConcurrentQueue{T}"/> 就够了。</summary>
    internal static class MainThreadDispatcher
    {
        private static readonly ConcurrentQueue<Action> queue = new ConcurrentQueue<Action>();

        /// <summary>从任意线程调用，把一个动作排队到下一次主线程 Drain。</summary>
        internal static void Enqueue(Action action)
        {
            if (action == null)
            {
                return;
            }

            queue.Enqueue(action);
        }

        /// <summary>只应由 <see cref="ResPump"/> 在主线程 <c>Update()</c> 里调用。</summary>
        internal static void Drain()
        {
            // 每帧最多执行 4096 个，排队的动作又排新动作时不会死循环。
            int budget = 4096;
            while (budget-- > 0 && queue.TryDequeue(out Action action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"[CradleLoader.Res] An action in the main-thread dispatch queue threw an exception: {ex}");
                }
            }
        }
    }
}
