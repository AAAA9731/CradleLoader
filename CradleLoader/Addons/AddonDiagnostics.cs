using System;
using System.Reflection;

namespace CradleLoader.Addons
{
    /// <summary>A faulty entry only skips that entry, so reporting itself must not throw.</summary>
    internal static class AddonDiagnostics
    {
        internal static void Report(Exception exception, string operation)
        {
            try
            {
                CLAPI.Errors.Report(exception, operation);
            }
            catch
            {
                // When Core diagnostics are not ready (or closed), the caller has already isolated this entry; stay silent.
            }
        }

        /// <summary>When a reflection call fails, the inner exception is the useful one.</summary>
        internal static Exception Unwrap(Exception exception) =>
            exception is TargetInvocationException invocation && invocation.InnerException != null
                ? invocation.InnerException
                : exception;
    }
}
