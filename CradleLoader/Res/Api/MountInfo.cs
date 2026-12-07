namespace CradleLoader.Res
{
    /// <summary>Read-only mount information exposed by <see cref="ModResources.Mounts"/>.</summary>
    public readonly struct MountInfo
    {
        /// <summary>Absolute path of the mount root (normalized with <c>Path.GetFullPath</c>).</summary>
        public string RootPath { get; }
        /// <summary>Mount priority; higher is probed first; on ties, later mounts are probed first.</summary>
        public int Priority { get; }

        internal MountInfo(string rootPath, int priority)
        {
            RootPath = rootPath;
            Priority = priority;
        }
    }
}
