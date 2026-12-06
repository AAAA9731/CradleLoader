using System;
using evt;
using XX;

namespace CradleLoader.Events
{
    /// <summary>取事件行里命令名之后的参数。</summary>
    internal static class EventLine
    {
        /// <summary>
        /// 和原版命令拿到的参数一样：用原版读取器切好的词（空格、tab、逗号都是分隔符，<c>$变量</c> 已经换成值，<c>//</c> 注释已去掉）。
        /// 不自己按原文切：行里有变量时读取器保存的原文已经是替换后的拼接，自己再切会和原版命令不一致。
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
        /// 当前命令所在的事件和行号，供报错用，例如 <c>event 'xxx', line 12</c>；事件名或行号取不到时只留能取到的那一项，两者都没有时返回 null。
        /// 行号和原版 <c>EV</c> 的报错一样：读取器的 <c>get_cur_line()</c> 是当前行的下标，这里 +1。出错时返回 null。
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

        /// <summary>报错消息尾部接的位置：有位置时为 <c> at {where}</c>，否则为空串。</summary>
        internal static string At(string where)
        {
            return (where == null) ? "" : " at " + where;
        }
    }
}
