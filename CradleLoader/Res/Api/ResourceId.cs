// Link-compiled by .work/harness/loaderharness: may use only the base class library (BCL), no game or Unity references.
using System;

namespace CradleLoader.Res
{
    /// <summary>
    /// The logical identity of a resource: mod namespace + kind + mount-relative path.
    /// <see cref="Path"/> is normalized on construction (slashes unified, extra slashes removed, lowercased) so different casing is not cached twice; the extension is optional and, when omitted, is probed by <see cref="Mounts.ResourceKindExtensions.CandidateExtensions"/> according to <see cref="Kind"/>.
    /// </summary>
    public readonly struct ResourceId : IEquatable<ResourceId>
    {
        /// <summary>The <c>modId</c> of the owning <see cref="ModResources"/>; case-sensitive.</summary>
        public string ModId { get; }
        /// <summary>Resource kind; decides which extensions are probed and what object is produced.</summary>
        public ResourceKind Kind { get; }
        /// <summary>Mount-relative path, normalized: backslashes become <c>/</c>, surrounding whitespace and slashes trimmed, repeated slashes merged, lowercased.</summary>
        public string Path { get; }

        /// <summary>Builds a resource identity; <paramref name="path"/> is normalized (see <see cref="Path"/>).</summary>
        public ResourceId(string modId, ResourceKind kind, string path)
        {
            if (string.IsNullOrEmpty(modId))
            {
                throw new ArgumentException("modId cannot be empty.", nameof(modId));
            }

            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("path cannot be empty.", nameof(path));
            }

            ModId = modId;
            Kind = kind;
            Path = Normalize(path);
        }

        private static string Normalize(string path)
        {
            string p = path.Replace('\\', '/').Trim().Trim('/');
            while (p.Contains("//"))
            {
                p = p.Replace("//", "/");
            }

            return p.ToLowerInvariant();
        }

        public bool Equals(ResourceId other) =>
            Kind == other.Kind
            && string.Equals(ModId, other.ModId, StringComparison.Ordinal)
            && string.Equals(Path, other.Path, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is ResourceId other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(ModId, Kind, Path);

        public override string ToString() => $"{ModId}:{Kind}:{Path}";

        public static bool operator ==(ResourceId left, ResourceId right) => left.Equals(right);
        public static bool operator !=(ResourceId left, ResourceId right) => !left.Equals(right);
    }
}
