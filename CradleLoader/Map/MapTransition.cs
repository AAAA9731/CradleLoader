using System;

namespace CradleLoader.Map
{
    /// <summary>换图操作的状态。</summary>
    public enum MapTransitionStatus
    {
        /// <summary>仍在进行中，尚未完成也未失败。</summary>
        Pending,
        /// <summary>切换成功完成。</summary>
        Completed,
        /// <summary>切换失败，原因见 <see cref="MapTransition.Error"/>。</summary>
        Failed,
    }

    /// <summary>创建、写盘和切换新地图这一操作的可观察句柄。</summary>
    public sealed class MapTransition
    {
        internal MapTransition(string targetKey, string filePath)
        {
            TargetKey = targetKey;
            FilePath = filePath;
        }

        /// <summary>目标地图 key。</summary>
        public string TargetKey { get; }
        /// <summary>写出的 .tmap 路径。</summary>
        public string FilePath { get; }
        /// <summary>Pending 直到 Completed 或 Failed。</summary>
        public MapTransitionStatus Status { get; private set; }
        /// <summary>失败时的异常；成功或仍在进行中时为 null。</summary>
        public Exception Error { get; private set; }
        /// <summary>Status 不再是 Pending 时为 true。</summary>
        public bool IsFinished => Status != MapTransitionStatus.Pending;

        /// <summary>成功或失败时触发一次。成功在 CradleLoader 下一次回调派发时触发；失败在失败发生的那一刻同步触发。</summary>
        public event Action<MapTransition> Finished;

        internal void Complete()
        {
            if (IsFinished)
            {
                return;
            }

            Status = MapTransitionStatus.Completed;
            NotifyFinished();
        }

        internal void Fail(Exception error)
        {
            if (IsFinished)
            {
                return;
            }

            Error = error;
            Status = MapTransitionStatus.Failed;
            NotifyFinished();
        }

        void NotifyFinished()
        {
            Action<MapTransition> handlers = Finished;
            if (handlers == null)
            {
                return;
            }

            foreach (Action<MapTransition> handler in handlers.GetInvocationList())
            {
                CLAPI.Errors.Guard(
                    () => handler(this),
                    "CradleLoader.Map transition callback");
            }
        }
    }
}
