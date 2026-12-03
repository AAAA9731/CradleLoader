using System;
using System.Collections.Generic;
using HarmonyLib;
using XX;

namespace CradleLoader.Localization.Patch
{
    /// <summary>
    /// 让 CradleLoader 文案表（内置文案、<c>.plang</c>、自定义魔法菜单名）里的 key 在原版所有查文本的路径上都能查到：<c>TX.Get</c>、
    /// <c>&amp;&amp;key</c> 写法（<c>TX.ReplaceTX</c> / <c>STB.AddTxA</c>，主菜单按钮、Designer 按钮标题都走这条）、
    /// <c>TX.GetA</c> 等最终都调 <c>TX.getTX</c>，所以挂在这里而不是 <c>TX.Get</c> 上。
    /// 原版优先：原版自己的表（当前语言 → 英文 → 默认语言，与原版回退顺序一致）里有这个 key 就放行走原版；
    /// 三处都没有才查文案表，查到就直接返回，不让原版记"找不到"；还查不到就放行，原版照常记错误。
    /// 注意：原版解析 <c>&amp;&amp;key</c> 时 key 只取字母、数字和下划线（<c>TX.isWMatch</c>），
    /// 带点号的 key 会被截断，要在原版控件里用的 key 只能由这三种字符组成。
    /// </summary>
    [HarmonyPatch(typeof(TX), nameof(TX.getTX))]
    internal static class Patch_TX_getTX
    {
        /// <summary>每个 key 一个复用的 <see cref="TX"/>，每次命中时把内容刷成当前语言的文案。</summary>
        static readonly Dictionary<string, TX> entries = new(StringComparer.Ordinal);

        static bool Prefix(string title, bool no_make, TX.TXFamily NowFam, ref TX __result)
        {
            // 显式指定语言族的查询（包括原版自己往英文/默认族的回退递归）和"查不到就新建"的查询原样放行，只接管"按当前语言查"。
            if (NowFam != null || !no_make || string.IsNullOrEmpty(title))
            {
                return true;
            }

            if (VanillaHas(title))
            {
                CLAPI.Localization.ReportVanillaCollision(title);
                return true;
            }

            if (!CLAPI.Localization.TryResolve(title, out string text))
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

                entry.setContent(text);
                __result = entry;
            }

            return false;
        }

        /// <summary>
        /// 原版 <c>TX.getTX</c> 按当前语言查得到这个 key 吗。顺序照搬原版：当前语言族；当前不是默认族时再看英文族（存在且不是当前族），最后看默认族。
        /// 语言表还没建好（当前族为 null）时按查不到处理。
        /// </summary>
        static bool VanillaHas(string title)
        {
            TX.TXFamily current = TX.TxCon;
            if (current == null)
            {
                return false;
            }

            if (current.Get(title) != null)
            {
                return true;
            }

            TX.TXFamily fallback = TX.TxConDef;
            if (current == fallback)
            {
                return false;
            }

            TX.TXFamily english = TX.TxConEng;
            if (english != null && english != current && english.Get(title) != null)
            {
                return true;
            }

            return fallback != null && fallback.Get(title) != null;
        }
    }
}
