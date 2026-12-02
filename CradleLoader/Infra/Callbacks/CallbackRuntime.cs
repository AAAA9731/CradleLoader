using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace CradleLoader.Infra
{
    /// <summary>
    /// 回调系统的唯一派发核心，只能在 Unity 主线程使用：<see cref="Enqueue"/> 与 <see cref="Drain"/> 都只在主线程调用，
    /// 队列与订阅表因此都不加锁。<see cref="Drain"/> 按入队顺序执行以保证跨事件因果顺序。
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
                        CLAPI.Errors.Report(ex, "Callback dispatch", typeof(CallbackRuntime).Assembly);
                    }
                }
            }
            finally
            {
                toRun.Clear();
                spare = toRun;
            }
        }

        /// <summary>
        /// 执行单个订阅者：统一处理耗时统计与异常隔离，异常只归因该订阅者，不影响其它订阅者。
        /// </summary>
        /// <param name="context">诊断统计用的事件名，例如 <c>MapOpened</c>。</param>
        /// <param name="label">面包屑与异常报告里显示的名字，由调用方预先拼好（例如 <c>Callback: MapOpened</c>）。</param>
        internal static void Invoke<TData>(EventHandler<TData> handler, object sender, TData data, string context, string label)
        {
            Assembly ownerAssembly = handler.Method?.DeclaringType?.Assembly;
            string ownerGuid = CallbackOwnerResolver.ResolveGuid(ownerAssembly);
            long start = Stopwatch.GetTimestamp();

            using (Diagnostics.DiagnosticsHost.Activity(label, ownerAssembly))
            {
                try
                {
                    handler(sender, data);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, label, ownerAssembly);
                    Diagnostics.DiagnosticsHost.RecordCallbackException(ownerGuid, context);
                }
            }

            double elapsedMs = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            Diagnostics.DiagnosticsHost.RecordCallbackInvocation(ownerGuid, context, elapsedMs);
        }

    }
}
