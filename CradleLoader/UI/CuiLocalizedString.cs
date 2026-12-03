// 被编进两个 nullable 设置不同的项目，固定语境避免一边刷警告。
#nullable disable

using CradleLoader.Localization;

namespace CradleLoader.UI
{
    /// <summary><c>.cui</c> 里"显示用字符串"的本地化键约定；转发至 <see cref="LocalizedString"/>。</summary>
    public static class CuiLocalizedString
    {
        /// <inheritdoc cref="LocalizedString.Prefix"/>
        public const string Prefix = LocalizedString.Prefix;

        /// <inheritdoc cref="LocalizedString.TryGetKey"/>
        public static bool TryGetKey(string raw, out string key) => LocalizedString.TryGetKey(raw, out key);
    }
}
