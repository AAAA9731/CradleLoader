using XX;

namespace CradleLoader.Addons.Adapters
{
    internal static class AdapterText
    {
        internal static string Resolve(string key, string fallback)
        {
            if (string.IsNullOrWhiteSpace(key)) return fallback ?? string.Empty;
            try
            {
                // 写成 &&key 的按显示用字符串求值，否则整串当作原版文本表的 key。
                string value = Localization.LocalizedString.TryGetKey(key, out _) ? CLAPI.Localization.Text(key) : TX.Get(key);
                return string.IsNullOrEmpty(value) ? fallback ?? key : value;
            }
            catch { return fallback ?? key; }
        }
    }
}
