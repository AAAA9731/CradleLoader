using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using nel;
using CradleLoader.Magic.Definitions;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// 一次施法的中间层实例：拥有时钟、同步上下文、等待表、取消源、Context 和作者 Task。生命周期：
    /// <list type="number">
    ///   <item><see cref="Start"/> 调用一次作者回调。</item>
    ///   <item>holder 每 Tick 调 <see cref="Tick"/>：推进时钟、完成到期等待、在主线程执行续体。Task 未结束时返回 true；
    ///         结束（完成、取消或异常）后返回 false，原版实体随之结束。</item>
    ///   <item>原版实体被外部结束时 <see cref="RequestCancel"/> 取消 Token，交给取消泵继续 Tick 驱动 <c>finally</c>，
    ///         最后 <see cref="Release"/>。</item>
    /// </list>
    /// </summary>
    internal sealed class MagicRuntimeInstance
    {
        private readonly object waitGate = new object();
        private readonly List<MagicWaiter> waiters = new List<MagicWaiter>();
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private readonly MagicClock clock = new MagicClock();
        private readonly MagicSynchronizationContext syncContext;
        private readonly MagicApi api;
        private readonly MagicRuntimeContext context;
        private readonly MagicItem item;
        private readonly int itemId;

        private Task rootTask;
        private bool outcomeReported;
        private bool released;
        private string cancelReason;

        internal MagicRuntimeInstance(MagicDefinition definition, MagicItem item, int instanceId, int mainThreadId)
        {
            Definition = definition;
            InstanceId = instanceId;
            this.item = item;
            itemId = item.id;

            syncContext = new MagicSynchronizationContext(mainThreadId);
            string label = definition.Id + "/" + instanceId.ToString(CultureInfo.InvariantCulture);
            api = new MagicApi(definition.ProviderAssembly, label);

            context = new MagicRuntimeContext(
                this,
                definition,
                instanceId,
                clock,
                new MagicEntity(item),
                item.Caster as m2d.M2Attackable,
                new MagicWorldServices(instanceId),
                api);
        }

        internal MagicDefinition Definition { get; }

        internal int InstanceId { get; }

        internal bool IsStarted => rootTask != null;

        /// <summary>作者 Task 是否已经走完（含取消与异常）。</summary>
        internal bool IsFinished => rootTask != null && rootTask.IsCompleted;

        /// <summary>绑定的原版实体是否还是这一次施法的那一个。</summary>
        internal bool OwnsItem(MagicItem candidate) => ReferenceEquals(candidate, item) && candidate.id == itemId;

        /// <summary>调用一次作者回调。回调同步抛出的异常和 Task 异常一样处理，只结束这一个实例。</summary>
        internal void Start()
        {
            if (rootTask != null)
            {
                throw new InvalidOperationException(
                    "RunAsync must be invoked exactly once per magic instance; instance " + InstanceId + " was started twice.");
            }

            MagicTaskCallback callback;
            try
            {
                callback = Definition.CreateCallback();
            }
            catch (Exception ex)
            {
                rootTask = FromException(ex);
                return;
            }

            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(syncContext);
            try
            {
                rootTask = callback(context, cancellation.Token) ?? Task.CompletedTask;
            }
            catch (Exception ex)
            {
                rootTask = FromException(ex);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        /// <summary>推进一个 Tick。返回 false 表示这次施法已经结束，原版实体可以回收。</summary>
        internal bool Tick(float deltaFrames)
        {
            if (rootTask == null)
            {
                return false;
            }

            clock.Advance(deltaFrames);

            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(syncContext);
            try
            {
                CompleteDueWaiters();
                syncContext.Drain(ReportLooseException);
                api.Tick(clock);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            if (!rootTask.IsCompleted)
            {
                return true;
            }

            ReportOutcomeOnce();
            return false;
        }

        /// <summary>请求取消。幂等；重复调用只保留第一个原因。</summary>
        internal void RequestCancel(string reason)
        {
            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            cancelReason = reason;
            try
            {
                cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // CTS 已 Dispose（Release 之后）时无需再取消。
            }
        }

        /// <summary>
        /// 最终清理，幂等：取消 Token 和剩余等待，丢弃排队续体，释放这次施法创建的对象与资源租约。
        /// 取消泵超时后 Task 可能还没结束，也会走到这里。Token 总会被取消，因为正常完成时
        /// 作者可能已把它交给了别处（后台任务、外部注册）。
        /// </summary>
        internal void Release()
        {
            if (released)
            {
                return;
            }

            released = true;

            RequestCancel("the magic task ended");
            ReportOutcomeOnce();
            CancelAllWaiters();
            syncContext.Clear();

            CLAPI.Errors.Guard(
                () => api.Close(),
                "releasing magic " + Definition.Id);

            cancellation.Dispose();
        }

        // ==================== 等待 ====================

        internal ValueTask Wait(MagicWaitKind kind, float targetFrames, Func<bool> predicate, CancellationToken callerToken)
        {
            if (cancellation.IsCancellationRequested)
            {
                return new ValueTask(Task.FromCanceled(cancellation.Token));
            }

            if (callerToken.IsCancellationRequested)
            {
                return new ValueTask(Task.FromCanceled(callerToken));
            }

            var waiter = new MagicWaiter(kind, targetFrames, predicate, callerToken);

            // 等待一般在主线程注册。作者用 ConfigureAwait(false) 时可能从线程池线程注册，所以这里加锁。
            lock (waitGate)
            {
                waiters.Add(waiter);
            }

            return waiter.Task;
        }

        private void CompleteDueWaiters()
        {
            bool cancelled = cancellation.IsCancellationRequested;

            List<MagicWaiter> resolved = null;
            lock (waitGate)
            {
                for (int i = waiters.Count - 1; i >= 0; i--)
                {
                    MagicWaiter waiter = waiters[i];
                    bool take = cancelled || waiter.CallerToken.IsCancellationRequested;

                    if (!take)
                    {
                        try
                        {
                            take = waiter.IsDue(clock);
                        }
                        catch (Exception ex)
                        {
                            waiters.RemoveAt(i);
                            waiter.Fault(ex);
                            continue;
                        }
                    }

                    if (!take)
                    {
                        continue;
                    }

                    waiters.RemoveAt(i);
                    (resolved ?? (resolved = new List<MagicWaiter>())).Add(waiter);
                }
            }

            if (resolved == null)
            {
                return;
            }

            // 完成动作放在锁外：TrySetResult 会把 await 的续体排进同步上下文，续体里再调用 Wait 时需要这把锁。
            foreach (MagicWaiter waiter in resolved)
            {
                if (cancellation.IsCancellationRequested)
                {
                    waiter.Cancel(cancellation.Token);
                }
                else if (waiter.CallerToken.IsCancellationRequested)
                {
                    waiter.Cancel(waiter.CallerToken);
                }
                else
                {
                    waiter.Complete();
                }
            }
        }

        private void CancelAllWaiters()
        {
            MagicWaiter[] snapshot;
            lock (waitGate)
            {
                snapshot = waiters.ToArray();
                waiters.Clear();
            }

            foreach (MagicWaiter waiter in snapshot)
            {
                waiter.Cancel(cancellation.Token);
            }
        }

        // ==================== 结果与归因 ====================

        private void ReportOutcomeOnce()
        {
            if (outcomeReported || rootTask == null || !rootTask.IsCompleted)
            {
                return;
            }

            outcomeReported = true;

            if (rootTask.IsFaulted)
            {
                AggregateException error = rootTask.Exception;
                if (error != null)
                {
                    CLAPI.Errors.Report(
                        error.GetBaseException(),
                        "running magic " + Definition.Id + " (instance " + InstanceId + ")");
                }

                return;
            }

            if (rootTask.IsCanceled && cancelReason != null)
            {
                MagicLog.Debug("magic " + Definition.Id + " instance " + InstanceId + " cancelled: " + cancelReason);
            }
        }

        private void ReportLooseException(Exception exception)
        {
            CLAPI.Errors.Report(
                exception,
                "resuming magic " + Definition.Id + " (instance " + InstanceId + ")");
        }

        private static Task FromException(Exception exception)
        {
            var source = new TaskCompletionSource<bool>();
            source.SetException(exception);
            return source.Task;
        }
    }
}
