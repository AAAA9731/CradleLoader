using System;
using System.Collections.Generic;

namespace CradleLoader.Localization
{
    /// <summary>语言代码的取值规则，内置文案与 <c>.plang</c> 共用这一份。</summary>
    internal static class Locales
    {
        /// <summary>游戏默认语言（日文）的 family key，见 <c>localization/___family__.txt</c>。</summary>
        internal const string DefaultFamily = "_";

        /// <summary>
        /// 按语言代码从 <paramref name="values"/> 里取文案：精确匹配 → 按 <c>-</c> 退一级（<c>"zh-cn"</c>→<c>"zh"</c>）
        /// → 游戏默认语言 <c>"_"</c> 视同 <c>"ja"</c>。空串视为没有这一份。都没有返回 null，由调用方决定兜底文本。
        /// </summary>
        internal static string Pick(IReadOnlyDictionary<string, string> values, string locale)
        {
            if (values == null || values.Count == 0 || string.IsNullOrEmpty(locale))
            {
                return null;
            }

            if (TryGet(values, locale, out string value))
            {
                return value;
            }

            int dash = locale.IndexOf('-');
            if (dash > 0 && TryGet(values, locale.Substring(0, dash), out value))
            {
                return value;
            }

            return locale == DefaultFamily && TryGet(values, "ja", out value) ? value : null;
        }

        /// <summary>游戏当前语言；启动极早期读不到时返回 null（按未知语言处理）。</summary>
        internal static string Current
        {
            get
            {
                try
                {
                    return CLAPI.Game.Localization.CurrentLocale;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        static bool TryGet(IReadOnlyDictionary<string, string> values, string locale, out string value)
        {
            return values.TryGetValue(locale, out value) && !string.IsNullOrEmpty(value);
        }
    }
}
