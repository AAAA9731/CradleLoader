using System;

namespace CradleLoader.Errors
{
    /// <summary>
    /// Error reporting, from <see cref="CLAPI.Errors"/>: report exceptions directly, or wrap calls into other code with <see cref="Guard(Action, string)"/>
    /// so exceptions are reported and swallowed on the spot. Reported errors go to the log and are listed on the error notice page when returning to the title screen.
    /// It does not determine which mod an error comes from: the notice page lists only the exception type and context; check the stack trace in the log.
    /// </summary>
    public sealed class ErrorsAPI
    {
        internal ErrorsAPI() { }

        /// <summary>Reports an exception; <paramref name="context"/> is a human-readable sentence shown in the log and on the notice page.</summary>
        public void Report(Exception exception, string context = null)
        {
            ErrorLog.Report(exception, context);
        }

        /// <summary>Runs code safely: if it throws, the exception is reported and swallowed. Returns whether it ran successfully.</summary>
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

        /// <summary>Version of <see cref="Guard(Action, string)"/> with a return value; returns <paramref name="fallback"/> on error.</summary>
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
        }    }
}
