using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace CradleLoader.Infra
{
    /// <summary>
    /// 主线程的延后执行队列：补丁和子系统在原版调用栈里不便当场做的事用 <see cref="Enqueue"/> 排队，
    /// 由 <see cref="Plugin.Update"/>/<see cref="Plugin.LateUpdate"/> 里的 <see cref="Drain"/> 按入队顺序执行，保证前后因果顺序。
    /// 只能在 Unity 主线程使用，队列因此不加锁。
    /// 游戏回调事件不在这里排队（<see cref="API.GameCallbackChannel{TData}"/> 在原版调用栈里当场同步发布），只借用 <see cref="Invoke{TData}"/> 隔离单个订阅者的异常。
    /// </summary>
    internal static class CallbackRuntime
    {
        static List<Action> pending = new(8);

        /// <summary>Drain 时与 <see cref="pending"/> 交换使用的备用列表，跑完后清空放回，避免每次都分配。</summary>
        static List<Action> spare;

        /// <summary>主线程的托管线程编号；-1 表示还没有记录（Plugin.Awake 之前）。</summary>
        static int mainThreadId = -1;

        /// <summary>记下当前线程为主线程，供 <see cref="Enqueue"/> 检查线程约定。由 Plugin.Awake 调用。</summary>
        internal static void CaptureMainThread() => mainThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;

        /// <summary>排到下一次 Drain 才派发；只能在主线程调用。非主线程入队时记录错误并丢弃，不入队。</summary>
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

        /// <summary>由 <see cref="Plugin.Update"/>/<see cref="Plugin.LateUpdate"/> 调用，把当前队列清空一次。</summary>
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
                        // 兜底派发本身的 bug；订阅者异常已在 Invoke 里单独隔离。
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

        /// <summary>执行单个订阅者：异常经 <see cref="CradleLoader.Errors.ErrorsAPI.Report"/> 上报（以 <paramref name="label"/> 为上下文），不影响其它订阅者。</summary>
        /// <param name="handler">要执行的订阅者。</param>
        /// <param name="sender">原样传给订阅者的 sender。</param>
        /// <param name="data">原样传给订阅者的事件数据。</param>
        /// <param name="label">错误记录里显示的名字，由调用方预先拼好（例如 <c>Callback: MapChanged</c>）。</param>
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
