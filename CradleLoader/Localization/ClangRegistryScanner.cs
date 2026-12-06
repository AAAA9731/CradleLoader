using CradleLoader.Content;

namespace CradleLoader.Localization
{
    /// <summary>
    /// 扫描已加载插件程序集里标了 <see cref="ClangAutoRegistrationAttribute"/> 的类，逐个构造实例并调用
    /// <see cref="IClangRegistrar.Register"/>，把 <c>.clang</c> 生成的文案登记进文案表。
    /// 发现＋调用交给 <see cref="ContentRegistrarScanner"/>。
    /// </summary>
    internal static class ClangRegistryScanner
    {
        /// <summary>由 <c>Plugin.Start</c> 调用一次：此时所有插件已完成 Awake，内置文案也早已登记。</summary>
        internal static void ScanAll()
        {
            int count = ContentRegistrarScanner.ScanAndRun<ClangAutoRegistrationAttribute, IClangRegistrar>(
                (registrar, type) => registrar.Register(),
                (e, type) => Errors.ErrorLog.ReportContent(Loader.ModulesAPI.ModNameOf(type.Assembly) ?? type.Assembly.GetName().Name,
                    $"[CradleLoader] Failed to auto-register {type.FullName}; skipped: {e}"));

            Plugin.Logger.LogMessage($"[CradleLoader] Registered localization text from {count} generated classes.");
        }
    }
}
