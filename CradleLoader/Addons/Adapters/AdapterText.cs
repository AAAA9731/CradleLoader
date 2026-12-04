namespace CradleLoader.Addons.Adapters
{
    internal static class AdapterText
    {
        /// <summary>定义里的文本：<c>&amp;&amp;key</c> 经 <c>CLAPI.Localization.Text</c> 求值（原版文本表优先，其次文案表和 .clang），其余原样显示。空白文本、求值为空或抛异常时用 fallback。</summary>
        internal static string Resolve(string text, string fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback ?? string.Empty;
            try
            {
                string value = CLAPI.Localization.Text(text);
                return string.IsNullOrEmpty(value) ? fallback ?? text : value;
            }
            catch { return fallback ?? text; }
        }
    }
}
