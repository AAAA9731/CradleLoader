using System;
using System.Collections.Generic;
using System.IO;

namespace CradleLoader.Res.Mounts
{
    /// <summary>One mod's mount list plus the resolve algorithm. Owned by <c>ModResources</c>, one per mod.</summary>
    internal sealed class MountTable
    {
        /// <summary>The single candidate suffix when extensions are not probed (<see cref="ResourceId.Path"/> is probed as is).</summary>
        private static readonly string[] NoSuffix = { "" };

        private readonly List<DirectoryMount> mounts = new List<DirectoryMount>();
        private int nextRegistrationOrder;

        internal IReadOnlyList<DirectoryMount> Mounts => mounts;

        /// <summary>Sorted by <see cref="DirectoryMount.Priority"/> descending, then by registration order descending (later registration wins).</summary>
        /// <remarks>Mounting the same physical folder again is idempotent and reuses the existing entry, so diagnostics do not list the folder twice.</remarks>
        internal DirectoryMount Add(string absoluteRoot, int priority)
        {
            // Throws here for an invalid path; the DirectoryMount constructor normalizes again and would throw the same exception.
            string fullPath = Path.GetFullPath(absoluteRoot);

            foreach (DirectoryMount existing in mounts)
            {
                if (string.Equals(existing.RootPath, fullPath, StringComparison.OrdinalIgnoreCase))
                {
                    return existing;
                }
            }

            DirectoryMount mount = new DirectoryMount(absoluteRoot, priority, nextRegistrationOrder++);
            mounts.Add(mount);
            mounts.Sort(CompareMounts);
            return mount;
        }

        private static int CompareMounts(DirectoryMount a, DirectoryMount b)
        {
            int byPriority = b.Priority.CompareTo(a.Priority);
            return byPriority != 0 ? byPriority : b.RegistrationOrder.CompareTo(a.RegistrationOrder);
        }

        /// <summary>Mounts first, extensions second, stopping at the first hit; on a miss <paramref name="probeLog"/> records every candidate tried.</summary>
        internal bool TryResolve(ResourceId id, out string absolutePath, out MountProbeLog probeLog) =>
            TryResolve(id, out absolutePath, out _, out probeLog);

        /// <summary>Same as above, and also returns the matching mount root, used by <see cref="Import.ImportMetaResolver"/> to look up <c>_import.json</c> level by level.</summary>
        internal bool TryResolve(ResourceId id, out string absolutePath, out string mountRoot, out MountProbeLog probeLog)
        {
            probeLog = new MountProbeLog(id);
            IReadOnlyList<string> suffixes = BuildCandidateSuffixes(id);

            foreach (DirectoryMount mount in mounts)
            {
                probeLog.BeginMount(mount.RootPath, mount.Priority);

                foreach (string suffix in suffixes)
                {
                    string relative = id.Path + suffix;

                    if (mount.TryResolveExact(relative, out string exact))
                    {
                        absolutePath = exact;
                        mountRoot = mount.RootPath;
                        return true;
                    }

                    probeLog.RecordMiss(relative);

                    if (mount.TryResolveCaseInsensitive(relative, out string caseInsensitive, out string actualCasing))
                    {
                        Plugin.Logger.LogWarning(
                            $"[CradleLoader.Res] {id} matched a file with inconsistent casing: expected \"{relative}\", " +
                            $"found \"{actualCasing}\" (mount {mount.RootPath}). Making the casing consistent is recommended.");
                        absolutePath = caseInsensitive;
                        mountRoot = mount.RootPath;
                        return true;
                    }
                }
            }

            absolutePath = null;
            mountRoot = null;
            return false;
        }

        /// <summary>If <see cref="ResourceId.Path"/> already has a candidate extension of its Kind, probes it as is; otherwise tries each candidate extension in turn.</summary>
        private static IReadOnlyList<string> BuildCandidateSuffixes(ResourceId id)
        {
            IReadOnlyList<string> extensions = id.Kind.CandidateExtensions();
            if (extensions.Count == 0)
            {
                return NoSuffix;
            }

            foreach (string ext in extensions)
            {
                if (id.Path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                {
                    return NoSuffix;
                }
            }

            return extensions;
        }
    }
}
