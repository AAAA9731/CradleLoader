using System;
using System.Threading;
using System.Threading.Tasks;

namespace CradleLoader.Magic.Runtime
{
    internal enum MagicWaitKind
    {
        /// <summary>下一次 Tick 就到期。</summary>
        NextTick,

        /// <summary>累计帧数到达 <see cref="MagicWaiter.TargetFrames"/> 时到期。</summary>
        Frames,

        /// <summary>谓词为真时到期；每 Tick 求值一次。</summary>
        Predicate,
    }

    /// <summary>
    /// 一个挂起的等待。到期和取消都在主线程的 Tick 里判定，所以不注册 <see cref="CancellationTokenRegistration"/>。
    /// 完成后 <c>await</c> 的续体由 <see cref="MagicSynchronizationContext"/> 排队，不在这里重入 Tick。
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

        /// <summary>作者传入的令牌。实例自己的令牌由 <see cref="MagicRuntimeInstance"/> 统一检查。</summary>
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
