// 被 .work/harness/loaderharness 链接编译：只能用基础库（BCL），不能引用游戏和 Unity。
using System;

namespace CradleLoader.Res
{
    /// <summary>资源在所有已注册挂载点下都找不到；<see cref="Exception.Message"/> 列出了每个探测过的候选路径。</summary>
    public sealed class ResourceNotFoundException : Exception
    {
        /// <summary>找不到的资源。</summary>
        public ResourceId Id { get; }

        /// <summary>用资源身份和说明构造；说明里应列出探测过的候选路径。</summary>
        public ResourceNotFoundException(ResourceId id, string message) : base(message)
        {
            Id = id;
        }
    }

    /// <summary>资源被找到，但解析/构造过程本身失败（文件损坏、格式不对等）。</summary>
    public sealed class ResourceLoadException : Exception
    {
        /// <summary>加载失败的资源。</summary>
        public ResourceId Id { get; }

        /// <summary>用资源身份、说明和底层异常构造。</summary>
        public ResourceLoadException(ResourceId id, string message, Exception inner = null)
            : base(message, inner)
        {
            Id = id;
        }
    }
}
