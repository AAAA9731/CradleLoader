using System;

namespace CradleLoader.Map
{
    /// <summary>Status of a map change operation.</summary>
    public enum MapTransitionStatus
    {
        /// <summary>Still running; neither completed nor failed yet.</summary>
        Pending,
        /// <summary>The switch completed successfully.</summary>
        Completed,
        /// <summary>The switch failed; see <see cref="MapTransition.Error"/> for why.</summary>
        Failed,
    }

    /// <summary>Observable handle of the operation creating, writing and switching to a new map.</summary>
    public sealed class MapTransition
    {
        internal MapTransition(string targetKey, string filePath)
        {
            TargetKey = targetKey;
            FilePath = filePath;
        }

        /// <summary>Target map key.</summary>
        public string TargetKey { get; }
        /// <summary>Path of the written .tmap.</summary>
        public string FilePath { get; }
        /// <summary>Pending until Completed or Failed.</summary>
        public MapTransitionStatus Status { get; private set; }
        /// <summary>The exception on failure; null on success or while still running.</summary>
        public Exception Error { get; private set; }
        /// <summary>true once Status is no longer Pending.</summary>
        public bool IsFinished => Status != MapTransitionStatus.Pending;

        /// <summary>Raised once on success or failure. Success is raised at CradleLoader's next callback dispatch; failure is raised synchronously the moment it happens.</summary>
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
