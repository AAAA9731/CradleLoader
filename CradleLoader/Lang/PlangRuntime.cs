using System.Collections.Generic;
using CradleLoader.Localization;

namespace CradleLoader.Lang
{
    /// <summary>
    /// <c>.plang</c> 生成代码的运行时落脚点，也是模组提供译文的唯一公开入口：生成的注册类在 <see cref="PlangRegistryScanner.ScanAll"/> 时
    /// 把各 Key 的文案 <see cref="Register"/> 进 CradleLoader 的文案表（<see cref="CLAPI.Localization"/>），生成的属性直接调 <see cref="Get"/> 取值。
    /// 进了文案表的 key 在原版查表（<c>TX.getTX</c>，含 <c>TX.Get</c> 与 <c>&amp;&amp;key</c> 写法）里也查得到，但原版自己有的 key 以原版为准。
    /// </summary>
    public static class PlangRuntime
    {
        /// <summary>
        /// 注册一个 Key 的文案（<paramref name="values"/> 应只含编辑器里启用的语言，语言代码大小写不敏感）。
        /// 同一 Key 重复注册时保留先注册的那份、记一行警告；给 key 加上自己的模组名前缀（如 <c>mymod_ok</c>）就不会撞。
        /// key 只用字母、数字和下划线，原版控件里的 <c>&amp;&amp;key</c> 写法才认得全。
        /// </summary>
        public static void Register(string key, string neutralValue, IReadOnlyDictionary<string, string> values)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            var text = new LocalizedText(neutralValue);
            if (values != null)
            {
                foreach (KeyValuePair<string, string> kv in values)
                {
                    // null 文案归一成空串：空串在取值时视为没有这一份，回退到中性值。
                    text[kv.Key] = kv.Value ?? "";
                }
            }

            CLAPI.Localization.Register(key, text, "[CradleLoader.Lang]");
        }

        /// <summary>
        /// 按游戏当前语言取这个 Key 在文案表里的文案，回退规则见 <see cref="Locales.Pick"/>，都没有时用中性值兜底。
        /// Key 未注册过返回 <c>null</c>（非空串）。
        /// </summary>
        public static string Get(string key)
        {
            return CLAPI.Localization.TryResolve(key, out string text) ? text : null;
        }
    }
}
