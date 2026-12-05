namespace CradleLoader.Events
{
    /// <summary>事件命令模块的启动入口，由 <c>Plugin.Start</c> 调用。</summary>
    internal static class EventModule
    {
        internal static void Initialize()
        {
            EventCommandRegistry.ScanAll();
        }
    }
}
