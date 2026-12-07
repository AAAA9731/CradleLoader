using CradleLoader.Content;

namespace CradleLoader.Localization
{
    /// <summary>
    /// Scans loaded plugin assemblies for classes marked with <see cref="ClangAutoRegistrationAttribute"/>, constructs each and calls
    /// <see cref="IClangRegistrar.Register"/>, registering strings generated from <c>.clang</c> in the string table.
    /// Discovery and invocation are done by <see cref="ContentRegistrarScanner"/>.
    /// </summary>
    internal static class ClangRegistryScanner
    {
        /// <summary>Called once by <c>Plugin.Start</c>: all plugins have finished Awake and built-in strings were registered long before.</summary>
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
