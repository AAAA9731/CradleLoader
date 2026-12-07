using System.Collections.Generic;
using System.Text;

namespace CradleLoader.Res.Mounts
{
    /// <summary>Records every candidate probed by one resolve attempt; on not-found it produces diagnostics listing all mounts/extensions tried.</summary>
    internal sealed class MountProbeLog
    {
        private sealed class MountAttempt
        {
            internal string RootPath;
            internal int Priority;
            internal readonly List<string> MissedCandidates = new List<string>();
        }

        private readonly ResourceId id;
        private readonly List<MountAttempt> attempts = new List<MountAttempt>();

        internal MountProbeLog(ResourceId id)
        {
            this.id = id;
        }

        internal void BeginMount(string rootPath, int priority)
        {
            attempts.Add(new MountAttempt { RootPath = rootPath, Priority = priority });
        }

        /// <summary>Records a candidate relative path that missed, under the mount of the latest <see cref="BeginMount"/>.</summary>
        internal void RecordMiss(string relativePath)
        {
            attempts[attempts.Count - 1].MissedCandidates.Add(relativePath);
        }

        internal string BuildMessage()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[CradleLoader.Res] Resource not found: ").Append(id).AppendLine();

            if (attempts.Count == 0)
            {
                // Common cause: loading was requested before Mount()/MountDefault().
                sb.AppendLine("  This mod has not registered any mount points yet -- was a fetch method called before Mount()/MountDefault()?");
                return sb.ToString();
            }

            sb.AppendLine("  Mount points tried (in priority order):");

            foreach (MountAttempt attempt in attempts)
            {
                sb.Append("    [").Append(attempt.Priority).Append("] ").Append(attempt.RootPath).AppendLine();
                foreach (string relativePath in attempt.MissedCandidates)
                {
                    sb.Append("          ").Append(relativePath).AppendLine("   does not exist");
                }
            }

            return sb.ToString();
        }
    }
}
