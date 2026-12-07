// 被 .work/harness/loaderharness 链接编译：只能用基础库（BCL），不能引用游戏和 Unity。
using System;

namespace CradleLoader.Res
{
    /// <summary>
    /// 一个资源的逻辑身份：模组命名空间 + 种类 + 挂载相对路径。
    /// <see cref="Path"/> 构造时会规范化（斜杠统一、去除多余斜杠、转小写）以避免大小写不同被重复缓存；扩展名可省略，省略时由 <see cref="Mounts.ResourceKindExtensions.CandidateExtensions"/> 按 <see cref="Kind"/> 探测。
    /// </summary>
    public readonly struct ResourceId : IEquatable<ResourceId>
    {
        /// <summary>所属 <see cref="ModResources"/> 的 <c>modId</c>，区分大小写。</summary>
        public string ModId { get; }
        /// <summary>资源种类，决定探测哪些扩展名和得到什么对象。</summary>
        public ResourceKind Kind { get; }
        /// <summary>挂载相对路径，已规范化：反斜杠换成 <c>/</c>、去掉首尾空白和首尾斜杠、合并连续斜杠、转小写。</summary>
        public string Path { get; }

        /// <summary>构造资源身份，<paramref name="path"/> 会被规范化（见 <see cref="Path"/>）。</summary>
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
