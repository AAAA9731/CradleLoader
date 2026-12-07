using System.Collections.Generic;
using System.IO;

namespace CradleLoader.Res.Mounts
{
    /// <summary>One root folder on disk. Looks up with the exact casing first, then falls back to a case-insensitive index; the index is built on first use and never updated (resource folders do not change at runtime).</summary>
    internal sealed class DirectoryMount
    {
        internal string RootPath { get; }
        internal int Priority { get; }
        internal int RegistrationOrder { get; }

        private Dictionary<string, string> lowercaseIndex;
        private bool indexed;

        internal DirectoryMount(string rootPath, int priority, int registrationOrder)
        {
            RootPath = Path.GetFullPath(rootPath);
            Priority = priority;
            RegistrationOrder = registrationOrder;
        }

        /// <summary>Exact-case hit.</summary>
        internal bool TryResolveExact(string relativePath, out string absolutePath)
        {
            string combined = Path.Combine(RootPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
            string sanitized = PathSandbox.Sanitize(RootPath, combined);
            if (sanitized != null && File.Exists(sanitized))
            {
                absolutePath = sanitized;
                return true;
            }

            absolutePath = null;
            return false;
        }

        /// <summary>Case-insensitive fallback; <paramref name="actualRelativeCasing"/> is the real casing on disk, used for the warning.</summary>
        internal bool TryResolveCaseInsensitive(string relativePath, out string absolutePath, out string actualRelativeCasing)
        {
            EnsureIndexed();

            string key = relativePath.Replace('\\', '/').ToLowerInvariant();
            if (lowercaseIndex.TryGetValue(key, out string actualRelative))
            {
                absolutePath = Path.Combine(RootPath, actualRelative.Replace('/', Path.DirectorySeparatorChar));
                actualRelativeCasing = actualRelative;
                return true;
            }

            absolutePath = null;
            actualRelativeCasing = null;
            return false;
        }

        private void EnsureIndexed()
        {
            if (indexed)
            {
                return;
            }

            indexed = true;
            lowercaseIndex = new Dictionary<string, string>();

            if (!Directory.Exists(RootPath))
            {
                return;
            }

            int rootLength = RootPath.Length;
            foreach (string file in Directory.EnumerateFiles(RootPath, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(rootLength)
                    .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Replace('\\', '/');
                lowercaseIndex[relative.ToLowerInvariant()] = relative;
            }
        }
    }
}
