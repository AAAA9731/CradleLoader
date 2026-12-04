using System;
using System.Reflection;

namespace CradleLoader.Addons
{
    /// <summary>单条内容出错只跳过该条，因此上报本身不能抛出。</summary>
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
                // Core 诊断尚未就绪（或已关闭）时，调用方已经隔离了这一条内容，静默即可。
            }
        }

        /// <summary>反射调用失败时，有用的是内层异常。</summary>
        internal static Exception Unwrap(Exception exception) =>
            exception is TargetInvocationException invocation && invocation.InnerException != null
                ? invocation.InnerException
                : exception;
    }
}
