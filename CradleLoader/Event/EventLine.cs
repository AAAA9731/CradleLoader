using System;
using evt;
using XX;

namespace CradleLoader.Events
{
    /// <summary>Gets the arguments after the command name in an event line.</summary>
    internal static class EventLine
    {
        /// <summary>
        /// Same arguments vanilla commands get: words split by the game's reader (space, tab and comma are separators, <c>$variables</c> are already replaced by values, <c>//</c> comments are removed).
        /// The raw text is not split here: when a line has variables, the reader's saved text is already the substituted concatenation, and splitting it again would differ from vanilla commands.
        /// </summary>
        internal static string[] SplitArgs(StringHolder rER)
        {
            int count = rER.clength;
            if (count <= 1)
            {
                return Array.Empty<string>();
            }

            var args = new string[count - 1];
            for (int i = 1; i < count; i++)
            {
                args[i - 1] = rER.getIndex(i) ?? "";
            }

            return args;
        }

        /// <summary>
        /// Event and line number of the current command, for error messages, e.g. <c>event 'xxx', line 12</c>; if the event name or line number is unavailable only the available part is kept, and null is returned when neither is available.
        /// Line numbers match vanilla <c>EV</c> errors: the reader's <c>get_cur_line()</c> is the current line's index, so +1 here. Returns null on error.
        /// </summary>
        internal static string Where(StringHolder rER)
        {
            try
            {
                string name = (rER as EvReader)?.name;
                int? line = (rER as CsvReader)?.get_cur_line() + 1;
                string ev = (name != null) ? "event '" + name + "'" : null;
                string ln = line.HasValue ? "line " + line.Value : null;
                if (ev == null)
                {
                    return ln;
                }

                return (ln == null) ? ev : ev + ", " + ln;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Location appended to error messages: <c> at {where}</c> when there is a location, otherwise an empty string.</summary>
        internal static string At(string where)
        {
            return (where == null) ? "" : " at " + where;
        }
    }
}
