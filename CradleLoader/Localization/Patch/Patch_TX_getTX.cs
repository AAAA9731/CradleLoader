using System;
using System.Collections.Generic;
using HarmonyLib;
using XX;

namespace CradleLoader.Localization.Patch
{
    /// <summary>
    /// 让通过 <see cref="CLAPI.Localization"/> 注册的 key 在原版所有查文本的路径上都能查到：<c>TX.Get</c>、
    /// <c>&amp;&amp;key</c> 写法（<c>TX.ReplaceTX</c> / <c>STB.AddTxA</c>，主菜单按钮、Designer 按钮标题都走这条）、
    /// <c>TX.GetA</c> 等最终都调 <c>TX.getTX</c>，所以挂在这里而不是 <c>TX.Get</c> 上。
    /// 命中就返回一个承载当前语言文案的 <see cref="TX"/>，否则放行走原版查表与回退。
    /// 注意：原版解析 <c>&amp;&amp;key</c> 时 key 只取字母、数字和下划线（<c>TX.isWMatch</c>），
    /// 带点号的 key 会被截断，要在原版控件里用 <c>&amp;&amp;</c> 写法的 key 不能带点号。
    /// </summary>
    [HarmonyPatch(typeof(TX), nameof(TX.getTX))]
    internal static class Patch_TX_getTX
    {
        /// <summary>
        /// 为真时 Prefix 直接放行。<see cref="LocalizationAPI"/> 自己查原版表前先置位，免得同一个 key 被 resolver 再问一遍。
        /// </summary>
        [ThreadStatic]
        internal static bool Bypass;

        /// <summary>每个 key 一个复用的 <see cref="TX"/>，每次命中时把内容刷成当前语言的文案。</summary>
        static readonly Dictionary<string, TX> entries = new(StringComparer.Ordinal);

        static bool Prefix(string title, TX.TXFamily NowFam, ref TX __result)
        {
            // 显式指定语言族的查询（包括原版自己往英文/默认族的回退递归）原样放行，只接管"按当前语言查"。
            if (Bypass || NowFam != null || title == null)
            {
                return true;
            }

            string resolved = CLAPI.Localization.Resolve(title);
            if (resolved == null)
            {
                return true;
            }

            lock (entries)
            {
                if (!entries.TryGetValue(title, out TX entry))
                {
                    entry = new TX(title);
                    entries.Add(title, entry);
                }

                entry.setContent(resolved);
                __result = entry;
            }

            return false;
        }
    }
}
