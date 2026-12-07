using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Main-thread deferred execution queue: patches and subsystems queue work they cannot do on the spot inside a vanilla call stack with <see cref="Enqueue"/>,
    /// and <see cref="Drain"/> in <see cref="Plugin.Update"/>/<see cref="Plugin.LateUpdate"/> runs it in queue order, preserving cause and effect.
    /// Unity main thread only, so the queue takes no lock.
    /// Game callback events are not queued here (<see cref="API.GameCallbackChannel{TData}"/> publishes synchronously inside the vanilla call stack); they only borrow <see cref="Invoke{TData}"/> to isolate each subscriber's exceptions.
    /// </summary>
    internal static class CallbackRuntime
    {
        static List<Action> pending = new(8);

        /// <summary>Spare list swapped with <see cref="pending"/> during Drain, cleared and put back afterwards to avoid allocating each time.</summary>
        static List<Action> spare;

        /// <summary>Managed thread id of the main thread; -1 means not recorded yet (before Plugin.Awake).</summary>
        static int mainThreadId = -1;

        /// <summary>Records the current thread as the main thread so <see cref="Enqueue"/> can check the threading rule. Called by Plugin.Awake.</summary>
        internal static void CaptureMainThread() => mainThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;

        /// <summary>Dispatches at the next Drain; main thread only. Enqueueing from another thread logs an error and drops the item.</summary>
        internal static void Enqueue(Action dispatch)
        {
            if (mainThreadId != -1 && System.Threading.Thread.CurrentThread.ManagedThreadId != mainThreadId)
            {
                Plugin.Logger.LogError(
                    $"[CradleLoader] Callback enqueued off the Unity main thread; callbacks are main-thread only, so this one is dropped.{Environment.NewLine}{Environment.StackTrace}");
                return;
            }

            pending.Add(dispatch);
        }

        /// <summary>Called by <see cref="Plugin.Update"/>/<see cref="Plugin.LateUpdate"/> to empty the current queue once.</summary>
        internal static void Drain()
        {
            if (pending.Count == 0)
            {
                return;
            }

            List<Action> toRun = pending;
            pending = spare ?? new List<Action>(8);
            spare = null;
            try
            {
                for (int i = 0; i < toRun.Count; i++)
                {
                    try
                    {
                        toRun[i]();
                    }
                    catch (Exception ex)
                    {
                        // Fallback for bugs in dispatch itself; subscriber exceptions are already isolated in Invoke.
                        CLAPI.Errors.Report(ex, "Callback dispatch");
                    }
                }
            }
            finally
            {
                toRun.Clear();
                spare = toRun;
            }
        }

        /// <summary>Runs one subscriber: exceptions are reported through <see cref="CradleLoader.Errors.ErrorsAPI.Report"/> (with <paramref name="label"/> as context) without affecting other subscribers.</summary>
        /// <param name="handler">Subscriber to run.</param>
        /// <param name="sender">sender passed as is to the subscriber.</param>
        /// <param name="data">Event data passed as is to the subscriber.</param>
        /// <param name="label">Name shown in the error record, prebuilt by the caller (e.g. <c>Callback: MapChanged</c>).</param>
        internal static void Invoke<TData>(EventHandler<TData> handler, object sender, TData data, string label)
        {
            try
            {
                handler(sender, data);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, label);
            }
        }

    }
}
