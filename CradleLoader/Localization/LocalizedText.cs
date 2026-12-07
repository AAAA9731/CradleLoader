using System;
using System.Collections.Generic;

namespace CradleLoader.Localization
{
    /// <summary>
    /// 一条多语言文案：兜底中性文本 + 若干语言覆盖。CradleLoader 的文案表（内置文案、<c>.clang</c> 文案）每个 key 存一条。
    /// 语言代码建议对齐 <c>CLAPI.Game.Localization.CurrentLocale</c>，大小写不敏感；取值规则见 <see cref="Pick"/>。
    /// </summary>
    public sealed class LocalizedText
    {
        readonly Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>新建一条文案，各语言的覆盖之后用索引器加。</summary>
        /// <param name="neutral">所有语言都未匹配时显示的兜底文本，建议填英文；null 当空串。</param>
        public LocalizedText(string neutral) => Neutral = neutral ?? "";

        /// <summary>兜底文本，永远非 null。</summary>
        public string Neutral { get; }

        /// <summary>某个语言代码下的覆盖文案；没有登记过读出来是 null。</summary>
        public string this[string locale]
        {
            get => locale != null && values.TryGetValue(locale, out string v) ? v : null;
            set
            {
                if (!string.IsNullOrEmpty(locale) && value != null)
                {
                    values[locale] = value;
                }
            }
        }

        /// <summary>按语言代码取文案，回退规则见 <see cref="Locales.Pick"/>；都没有时返回 <see cref="Neutral"/>。</summary>
        internal string Pick(string locale) => Locales.Pick(values, locale) ?? Neutral;
    }
}
