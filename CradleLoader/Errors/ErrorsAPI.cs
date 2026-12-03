using System;

namespace CradleLoader.Errors
{
    /// <summary>
    /// 错误上报，从 <see cref="CLAPI.Errors"/> 取：主动上报异常，或用 <see cref="Guard(Action, string)"/>
    /// 包一层调用别人的代码，异常就地上报并吞掉。上报的错误写进日志，并在回到标题画面时列在错误告知页上。
    /// 不判断错误出自哪个模组：告知页只列异常类型和上下文，追查看日志里的堆栈。
    /// </summary>
    public sealed class ErrorsAPI
    {
        internal ErrorsAPI() { }

        /// <summary>上报一个异常；<paramref name="context"/> 是给人看的一句话，会出现在日志和告知页上。</summary>
        public void Report(Exception exception, string context = null)
        {
            ErrorLog.Report(exception, context);
        }

        /// <summary>安全地执行一段代码：抛异常就上报并吞掉，返回是否执行成功。</summary>
        public bool Guard(Action action, string context)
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
                ErrorLog.Report(ex, context);
                return false;
            }
        }

        /// <summary><see cref="Guard(Action, string)"/> 的有返回值版本；出错时返回 <paramref name="fallback"/>。</summary>
        public T Guard<T>(Func<T> func, T fallback, string context)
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
                ErrorLog.Report(ex, context);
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
    }
}
