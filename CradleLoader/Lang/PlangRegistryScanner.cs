using CradleLoader.Content;

namespace CradleLoader.Lang
{
    /// <summary>
    /// 扫描已加载插件程序集里标了 <see cref="PlangAutoRegistrationAttribute"/> 的类，逐个构造实例并调用
    /// <see cref="IPlangRegistrar.Register"/>；Key/文案现已编译期生成进代码，取代旧版运行时目录扫描。
    /// 发现＋调用交给 <see cref="ContentRegistrarScanner"/>；扫描同时是 key 冲突判定现场：每个注册类调用前
    /// 先点名所属程序集（<see cref="PlangConflictGuard.CurrentSource"/>），全部结束后由
    /// <see cref="PlangConflictGuard.Seal"/> 汇总处置。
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
                (registrar, type) =>
                {
                    // 点名当前注册方供 PlangRuntime.Register 判断 key 冲突；finally 清空以免影响扫描之后的直接调用。
                    PlangConflictGuard.CurrentSource = type.Assembly;
                    try
                    {
                        registrar.Register();
                    }
                    finally
                    {
                        PlangConflictGuard.CurrentSource = null;
                    }
                },
                (e, type) => Plugin.Logger.LogError($"[CradleLoader.Lang] Failed to auto-register {type.FullName}; skipped: {e}"));

            Plugin.Logger.LogMessage($"[CradleLoader.Lang] Registered localization text from {count} generated classes.");

            // 所有注册都到齐了才处置冲突：一次启动只报一条致命错误，列全所有撞车的 key。
            PlangConflictGuard.Seal();
        }
    }
}
