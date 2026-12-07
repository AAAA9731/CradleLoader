using System;
using System.IO;

namespace CradleLoader.Res.Mounts
{
    /// <summary>Path escape check: runs <see cref="Path.GetFullPath(string)"/> on the combined path, then verifies the result is inside the mount root.</summary>
    internal static class PathSandbox
    {
        /// <summary>Returns the normalized absolute path; returns null if <paramref name="combinedPath"/> escapes <paramref name="root"/> or is invalid.</summary>
        internal static string Sanitize(string root, string combinedPath)
        {
            string rootFull;
            string full;
            try
            {
                rootFull = Path.GetFullPath(root);
                full = Path.GetFullPath(combinedPath);
            }
            catch
            {
                return null;
            }

            string rootWithSep = rootFull.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            if (full.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase)
                || string.Equals(full, rootFull, StringComparison.OrdinalIgnoreCase))
            {
                return full;
            }

            return null;
        }
    }
}
