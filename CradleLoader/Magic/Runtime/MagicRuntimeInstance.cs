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
    /// Middle-layer instance of one cast: owns the clock, synchronization context, wait table, cancellation source, Context and author Task. Lifecycle:
    /// <list type="number">
    ///   <item><see cref="Start"/> calls the author callback once.</item>
    ///   <item>The holder calls <see cref="Tick"/> every Tick: advances the clock, completes due waits and runs continuations on the main thread. Returns true while the Task is running;
    ///         false once it ends (completed, canceled or faulted), and the vanilla entity ends with it.</item>
    ///   <item>When the vanilla entity is ended externally, <see cref="RequestCancel"/> cancels the Token and the cancellation pump keeps Ticking to drive <c>finally</c>,
    ///         then <see cref="Release"/>.</item>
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

        /// <summary>Whether the author Task has finished (including cancellation and exceptions).</summary>
        internal bool IsFinished => rootTask != null && rootTask.IsCompleted;

        /// <summary>Whether the bound vanilla entity is still the one from this cast.</summary>
        internal bool OwnsItem(MagicItem candidate) => ReferenceEquals(candidate, item) && candidate.id == itemId;

        /// <summary>Calls the author callback once. Exceptions thrown synchronously by the callback are handled like Task exceptions and end only this instance.</summary>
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

        /// <summary>Advances one Tick. false means the cast has ended and the vanilla entity can be recycled.</summary>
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

        /// <summary>Requests cancellation. Idempotent; repeated calls keep only the first reason.</summary>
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
                // No need to cancel once the CTS is disposed (after Release).
            }
        }

        /// <summary>
        /// Final cleanup, idempotent: cancels the Token and remaining waits, drops queued continuations, releases objects and resource leases created by this cast.
        /// Also reached when the cancellation pump times out and the Task may not have ended. The Token is always canceled, because on normal completion
        /// the author may have handed it elsewhere (background work, external registrations).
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

        // ==================== Waits ====================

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

            // Waits are usually registered on the main thread. With ConfigureAwait(false) the author may register from a thread pool thread, so this locks.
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

            // Completion runs outside the lock: TrySetResult queues the await continuation into the synchronization context, and a continuation calling Wait needs this lock.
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

        // ==================== Results and attribution ====================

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
