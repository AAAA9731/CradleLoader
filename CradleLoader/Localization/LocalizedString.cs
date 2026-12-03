// 本文件被链接进 nullable 设置不同的两个项目，固定语境以避免一边刷警告。
#nullable disable

namespace CradleLoader.Localization
{
    /// <summary>
    /// "显示用字符串"本地化键约定的唯一判定实现，与原版一致：<c>&amp;&amp;</c> 开头表示本地化键，其余（包括单个 <c>&amp;</c>）都是字面文字。
    /// 与原版内联写法（<c>TX.ReplaceTX</c>）不同的是，这里把 <c>&amp;&amp;</c> 之后的整段都当作 key，不按字母、数字、下划线截断；
    /// 但要让同一个 key 在原版控件里也能用，key 只应由字母、数字和下划线组成（如 <c>mymod_ok</c>）。
    /// 被多个模块（设置项文案、.pui 编译期展开、编辑器预览）共用；因链接进 net472 VSIX 编译，不得引用 UnityEngine / XX / BepInEx 或 CradleLoader 其它类型。
    /// </summary>
    public static class LocalizedString
    {
        /// <summary>本地化键的前缀。</summary>
        public const string Prefix = "&&";

        /// <summary><paramref name="raw"/> 是本地化键（<c>&amp;&amp;</c> 开头，键非空）时返回 true，<paramref name="key"/> 为去掉前缀后的整段内容。</summary>
        public static bool TryGetKey(string raw, out string key)
        {
            key = null;

            // 长度 <= 2 排除 null/空串及单独一个 "&&"。
            if (raw == null || raw.Length <= Prefix.Length || !raw.StartsWith(Prefix, System.StringComparison.Ordinal))
            {
                return false;
            }

            key = raw.Substring(Prefix.Length);
            return true;
        }
    }
}
