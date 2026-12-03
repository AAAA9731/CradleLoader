using System;
using CradleLoader.Errors;

namespace CradleLoader.API
{
    /// <summary>
    /// 调原版代码的唯一一套保护：原版抛出的异常在这里拦下、记进错误日志（记在调用 API 的模组头上），再返回回退值。
    /// 静态入口直接用这里；实例包装器用 <see cref="GameInstance{TNative}"/> 上同名的 Read/Act，它们出错时也走 <see cref="Fail"/>。
    /// 正常会遇到的"还没就绪"（地图没加载、存档没读）由调用方先判空，不靠异常兜底。
    /// </summary>
    internal static class GameCall
    {
        /// <summary>读原版状态；原版抛异常时记日志并返回 <paramref name="fallback"/>。</summary>
        internal static TValue Read<TValue>(Func<TValue> read, TValue fallback, string context)
        {
            try
            {
                return read();
            }
            catch (Exception ex)
            {
                Fail(ex, context);
                return fallback;
            }
        }

        /// <summary>改原版状态，返回是否执行完毕；原版抛异常时记日志并返回 <c>false</c>。</summary>
        internal static bool Act(Action act, string context)
        {
            try
            {
                act();
                return true;
            }
            catch (Exception ex)
            {
                Fail(ex, context);
                return false;
            }
        }

        /// <summary>有结果的写操作，规则同 <see cref="Read"/>。</summary>
        internal static TValue Act<TValue>(Func<TValue> act, TValue fallback, string context) => Read(act, fallback, context);

        /// <summary>记一次原版异常。异常堆栈里只有原版和 CradleLoader 的帧，来源模组要从当前调用栈往上找。</summary>
        internal static void Fail(Exception exception, string context)
            => ErrorLog.Report(exception, context, Culprits.FromStackOrCaller(exception));
    }
}
