using System;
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
    }
}
