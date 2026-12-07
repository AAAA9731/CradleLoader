namespace CradleLoader.Res
{
    /// <summary><see cref="ModResources.Mounts"/> 对外暴露的只读挂载点信息。</summary>
    public readonly struct MountInfo
    {
        /// <summary>挂载根目录的绝对路径（已经 <c>Path.GetFullPath</c> 规范化）。</summary>
        public string RootPath { get; }
        /// <summary>挂载优先级，越大越先探测；相同时后挂载的先探测。</summary>
        public int Priority { get; }

        internal MountInfo(string rootPath, int priority)
        {
            RootPath = rootPath;
            Priority = priority;
        }
    }
}
