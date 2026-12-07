using System;
using System.Threading;
using System.Threading.Tasks;

namespace CradleLoader.Magic.Runtime
{
    internal enum MagicWaitKind
    {
        /// <summary>Due on the next Tick.</summary>
        NextTick,

        /// <summary>Due when accumulated frames reach <see cref="MagicWaiter.TargetFrames"/>.</summary>
        Frames,

        /// <summary>Due when the predicate is true; evaluated once per Tick.</summary>
        Predicate,
    }

    /// <summary>
    /// A pending wait. Expiry and cancellation are both decided in the main-thread Tick, so no <see cref="CancellationTokenRegistration"/> is registered.
    /// After completion, the <c>await</c> continuation is queued by <see cref="MagicSynchronizationContext"/>, not re-entered into Tick here.
    /// </summary>
    internal sealed class MagicWaiter
    {
        private readonly TaskCompletionSource<bool> source =
            new TaskCompletionSource<bool>(TaskCreationOptions.None);

        internal MagicWaiter(MagicWaitKind kind, float targetFrames, Func<bool> predicate, CancellationToken callerToken)
        {
            Kind = kind;
            TargetFrames = targetFrames;
            Predicate = predicate;
            CallerToken = callerToken;
        }

        internal MagicWaitKind Kind { get; }

        internal float TargetFrames { get; }

        internal Func<bool> Predicate { get; }

        /// <summary>Token passed by the author. The instance's own token is checked by <see cref="MagicRuntimeInstance"/>.</summary>
        internal CancellationToken CallerToken { get; }

        internal ValueTask Task => new ValueTask(source.Task);

        internal bool IsDue(MagicClock clock)
        {
            switch (Kind)
            {
                case MagicWaitKind.NextTick:
                    return true;
                case MagicWaitKind.Frames:
                    return clock.ElapsedFrames >= TargetFrames;
                case MagicWaitKind.Predicate:
                    return Predicate == null || Predicate();
                default:
                    return true;
            }
        }

        internal void Complete() => source.TrySetResult(true);

        internal void Cancel(CancellationToken token) => source.TrySetCanceled(token);

        internal void Fault(Exception exception) => source.TrySetException(exception);
    }
}
