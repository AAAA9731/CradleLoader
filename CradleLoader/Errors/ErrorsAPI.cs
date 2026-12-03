using System;
using System.Reflection;

namespace CradleLoader.Errors
{
    /// <summary>
    /// 错误上报，从 <see cref="CLAPI.Errors"/> 取：主动上报异常，或用 <see cref="Guard(Action, string, Assembly)"/>
    /// 包一层调用别人的代码，异常就地上报并吞掉。上报的错误写进日志，并在回到标题画面时列在错误告知页上。
    /// </summary>
    public sealed class ErrorsAPI
    {
        internal ErrorsAPI() { }

        /// <summary>上报一个异常，来源模组按堆栈推断；<paramref name="context"/> 是给人看的一句话，会出现在日志和告知页上。</summary>
        public void Report(Exception exception, string context = null)
        {
            ErrorLog.Report(exception, context, null);
        }

        /// <summary>上报一个异常并直接点名来源，跳过堆栈推断——调用方已知是谁的错时用这个。</summary>
        /// <param name="culprit">来源所在的程序集，通常是 <c>someObject.GetType().Assembly</c>。</param>
        public void Report(Exception exception, string context, Assembly culprit)
        {
            ErrorLog.Report(exception, context, culprit);
        }

        /// <summary>
        /// 安全地执行一段代码：抛异常就上报并吞掉，返回是否执行成功。
        /// <paramref name="culprit"/> 留空时按 <paramref name="action"/> 自己所在的程序集算账；如果传入的是
        /// CradleLoader 自己的 lambda 而它内部才调模组代码，需显式传入模组程序集，否则会记在 CradleLoader 头上。
        /// </summary>
        public bool Guard(Action action, string context, Assembly culprit = null)
        {
            if (action == null)
            {
                return true;
            }

            try
            {
                action();
                return true;
            }
            catch (Exception ex)
            {
                ErrorLog.Report(ex, context, culprit ?? OwnerOf(action));
                return false;
            }
        }

        /// <summary><see cref="Guard(Action, string, Assembly)"/> 的有返回值版本；出错时返回 <paramref name="fallback"/>。</summary>
        public T Guard<T>(Func<T> func, T fallback, string context, Assembly culprit = null)
        {
            if (func == null)
            {
                return fallback;
            }

            try
            {
                return func();
            }
            catch (Exception ex)
            {
                ErrorLog.Report(ex, context, culprit ?? OwnerOf(func));
                return fallback;
            }
        }

        /// <summary>
        /// 报出一个致命错误：模组环境坏了、这一局不该继续。CradleLoader 会写日志并在标题画面拦住玩家，只留"退出游戏"一个出口
        /// （单个功能坏掉请用 <see cref="Report(Exception, string)"/>）。用在模块初始化阶段；只登记，不阻塞、不抛异常、不结束进程。
        /// </summary>
        public void Fatal(FatalError fatal)
        {
            ErrorLog.Fatal(fatal);
        }

        /// <summary>本局是否已经报出过致命错误。</summary>
        public bool IsFatal => ErrorLog.FatalCount > 0;

        static Assembly OwnerOf(Delegate action)
        {
            try
            {
                return action.Method?.DeclaringType?.Assembly;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
