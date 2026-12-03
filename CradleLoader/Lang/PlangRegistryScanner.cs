using CradleLoader.Content;

namespace CradleLoader.Lang
{
    /// <summary>
    /// 扫描已加载插件程序集里标了 <see cref="PlangAutoRegistrationAttribute"/> 的类，逐个构造实例并调用
    /// <see cref="IPlangRegistrar.Register"/>；Key/文案现已编译期生成进代码，取代旧版运行时目录扫描。
    /// 发现＋调用交给 <see cref="ContentRegistrarScanner"/>。
    /// </summary>
    internal static class PlangRegistryScanner
    {
        static bool scanned;

        /// <summary>由 <see cref="LangModule.Initialize"/> 调用一次。</summary>
        internal static void ScanAll()
        {
            if (scanned)
            {
                return;
            }

            scanned = true;

            int count = ContentRegistrarScanner.ScanAndRun<PlangAutoRegistrationAttribute, IPlangRegistrar>(
                (registrar, type) => registrar.Register(),
                (e, type) => Plugin.Logger.LogError($"[CradleLoader.Lang] Failed to auto-register {type.FullName}; skipped: {e}"));

            Plugin.Logger.LogMessage($"[CradleLoader.Lang] Registered localization text from {count} generated classes.");

        }
    }
}
