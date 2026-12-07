using System;

namespace CradleLoader.Res.Pxls
{
    /// <summary>
    /// Logical identity of a game PXLS: bundle logical path + PXLS name, for example <c>EvImg/__ev_n.pxls</c>.
    /// Only logical paths are accepted, not absolute disk paths: borrowing game resources is not a way to read arbitrary files.
    /// </summary>
    public readonly struct GamePxlsId : IEquatable<GamePxlsId>
    {
        /// <summary>Normalized logical path, with <c>/</c> separators and no extension.</summary>
        public string LogicalPath { get; }

        private GamePxlsId(string logicalPath) => LogicalPath = logicalPath;

        /// <summary>The bundle folder part; empty string when there is no folder.</summary>
        public string Bundle
        {
            get
            {
                if (string.IsNullOrEmpty(LogicalPath))
                    return "";
                int slash = LogicalPath.LastIndexOf('/');
                return slash < 0 ? "" : LogicalPath.Substring(0, slash);
            }
        }

        /// <summary>The PXLS name (last segment, without extension).</summary>
        public string Name
        {
            get
            {
                if (string.IsNullOrEmpty(LogicalPath))
                    return "";
                int slash = LogicalPath.LastIndexOf('/');
                return slash < 0 ? LogicalPath : LogicalPath.Substring(slash + 1);
            }
        }

        /// <summary>Whether this is an empty identity (<c>default</c>), i.e. has no <see cref="LogicalPath"/>.</summary>
        public bool IsEmpty => string.IsNullOrEmpty(LogicalPath);

        /// <summary>
        /// Parses a logical path. Rejects absolute paths, drive letters, empty segments and <c>..</c>; a trailing <c>.pxls</c> is removed.
        /// </summary>
        public static bool TryParse(string value, out GamePxlsId id)
        {
            id = default;

            if (string.IsNullOrEmpty(value))
                return false;

            string path = value.Replace('\\', '/').Trim();

            if (path.Length == 0 || path[0] == '/' || path.IndexOf(':') >= 0)
                return false;

            if (path.EndsWith(".pxls", StringComparison.OrdinalIgnoreCase))
                path = path.Substring(0, path.Length - 5);

            if (path.Length == 0 || path[path.Length - 1] == '/')
                return false;

            foreach (string segment in path.Split('/'))
            {
                if (segment.Length == 0 || segment == "." || segment == "..")
                    return false;
            }

            id = new GamePxlsId(path);
            return true;
        }

        /// <summary>Same as <see cref="TryParse"/>, but throws <see cref="ArgumentException"/> when invalid.</summary>
        public static GamePxlsId Parse(string value) =>
            TryParse(value, out GamePxlsId id) ? id : throw new ArgumentException($"`{value}` is not a valid game PXLS logical path.", nameof(value));

        public bool Equals(GamePxlsId other) => string.Equals(LogicalPath, other.LogicalPath, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is GamePxlsId other && Equals(other);

        public override int GetHashCode() => LogicalPath?.GetHashCode() ?? 0;

        public override string ToString() => LogicalPath ?? "";
    }
}
