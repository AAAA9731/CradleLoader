using System;
using System.Collections.Generic;
using XX;

namespace CradleLoader.Localization
{
    /// <summary>
    /// 显示用字符串的求值入口，从 <see cref="CLAPI.Localization"/> 取。约定与原版一致：<c>&amp;&amp;key</c> 是本地化键，其余原样显示（见 <see cref="LocalizedString"/>）。
    /// 查 key 时原版优先：游戏自己的文本表（当前语言 → 英文 → 默认语言）有这个 key 就用原版的，都没有才查 CradleLoader 的文案表。
    /// 文案表只有一张：CradleLoader 自己的内置文案（<c>Plugin.Awake</c> 时登记）、模组 <c>.clang</c> 的文案（<see cref="ClangRuntime"/>）
    /// 和自定义魔法的菜单名都在里面；模组提供译文只走 <c>.clang</c>。
    /// </summary>
    public sealed class LocalizationAPI
    {
        internal LocalizationAPI() { }

        /// <summary>key（不带 <c>&amp;&amp;</c>）→ 文案。只在启动和内容注册时写入，之后只读。</summary>
        readonly Dictionary<string, LocalizedText> texts = new(StringComparer.Ordinal);

        /// <summary>已经报过"和原版撞 key"的 key，每个只报一次。</summary>
        readonly HashSet<string> reportedCollisions = new(StringComparer.Ordinal);

        /// <summary>当前线程正在解析别名时为 true，期间遇到的 <c>&amp;&amp;</c> 文本原样返回，防止 A→B→A 死循环。</summary>
        [ThreadStatic] private static bool resolvingAlias;

        /// <summary>
        /// 把"显示用字符串"求值为最终文案：<c>&amp;&amp;</c> 开头的把后面整段当作 key 查表，其余原样返回；<paramref name="raw"/> 为 null 时返回 null。
        /// 查表顺序为原版文本表 → CradleLoader 文案表 → key 本身（兜底显示 key，便于定位漏登记的文案）。
        /// </summary>
        public string Text(string raw)
        {
            if (!LocalizedString.TryGetKey(raw, out string key))
            {
                return raw;
            }

            // 走 TX.getTX：Patch_TX_getTX 在这里按"原版优先、再查文案表"的顺序作答，与原版控件里的 &&key 同一条路。
            // 极早期 TX 的语言表未建好时原版会抛异常，须接住，免得拖垮整个界面；此时退回只查文案表。
            try
            {
                TX tx = TX.getTX(key, no_make: true, no_error: true);
                if (tx != null)
                {
                    return tx.text;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger?.LogWarning($"[CradleLoader] The vanilla lookup threw while querying localization key \"{key}\": {e.Message}");
            }

            return TryResolve(key, out string text) ? text : key;
        }

        /// <summary><see cref="Text"/> 的数组版；null 进 null 出。</summary>
        public string[] TextAll(string[] raw)
        {
            if (raw == null)
            {
                return null;
            }

            var result = new string[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                result[i] = Text(raw[i]);
            }

            return result;
        }

        /// <summary>
        /// 往文案表登记一条文案。<paramref name="key"/> 写裸 key 或 <c>&amp;&amp;key</c> 都行。
        /// 同一个 key 只认第一次登记：CradleLoader 的内置文案在 <c>Plugin.Awake</c> 登记，早于一切 <c>.clang</c>，不会被模组顶掉；后来的记一条警告后丢弃。
        /// </summary>
        /// <param name="source">日志前缀，指明是谁在登记。</param>
        internal void Register(string key, LocalizedText text, string source = "[CradleLoader]")
        {
            key = BareKey(key);
            if (string.IsNullOrEmpty(key) || text == null)
            {
                return;
            }

            if (texts.ContainsKey(key))
            {
                Plugin.Logger?.LogWarning($"{source} The localization key \"{key}\" is registered more than once; the first text is kept.");
                return;
            }

            texts.Add(key, text);
        }

        /// <summary>
        /// 登记一条 CradleLoader 内置文案，四种语言必须写齐：英文（兜底，其它语言也显示它）、简体中文、繁体中文、日文。
        /// <paramref name="key"/> 用各文案表里的 <c>&amp;&amp;key</c> 常量。
        /// </summary>
        internal void Register(string key, string en, string zh, string zhTc, string ja)
        {
            Register(key, new LocalizedText(en)
            {
                ["zh"] = zh,
                ["zh-tc"] = zhTc,
                ["ja"] = ja,
            });
        }

        /// <summary>文案表里有没有这个 key（裸 key）。</summary>
        internal bool Contains(string key) => key != null && texts.ContainsKey(key);

        /// <summary>
        /// 只查文案表、不经原版表，<paramref name="locale"/> 省略时取游戏当前语言；<paramref name="raw"/> 写 <c>&amp;&amp;key</c>。
        /// 供标题告知页使用：它们要在本地化机制自身出问题时也能显示，模组环境提示页还要按页内选的语言取文案。
        /// 未登记返回 key 本身，便于发现漏登记的文案。
        /// </summary>
        internal string Builtin(string raw, string locale = null)
        {
            string key = BareKey(raw);
            return key != null && texts.TryGetValue(key, out LocalizedText text) ? text.Pick(locale ?? Locales.Current) : key;
        }

        /// <summary>按游戏当前语言查文案表（裸 key），不看原版表；文案是 <c>&amp;&amp;key</c> 时再经 <see cref="Text"/> 解析，这一步会查原版表。供 <see cref="Patch.Patch_TX_getTX"/> 与 <see cref="ClangRuntime.Get"/> 使用。</summary>
        internal bool TryResolve(string key, out string text)
        {
            if (key != null && texts.TryGetValue(key, out LocalizedText entry))
            {
                text = entry.Pick(Locales.Current);

                // 自定义魔法的名字写成 &&key 时要跟随游戏语言，所以这里多解析一层。
                if (!resolvingAlias && LocalizedString.TryGetKey(text, out string other) && other != key)
                {
                    resolvingAlias = true;
                    try
                    {
                        text = Text(text);
                    }
                    finally
                    {
                        resolvingAlias = false;
                    }
                }

                return true;
            }

            text = null;
            return false;
        }

        /// <summary>原版文本表里已有 <paramref name="key"/> 时由 <see cref="Patch.Patch_TX_getTX"/> 调用：文案表里也有同名 key 就记一条警告（每个 key 一次），原版的文案生效。</summary>
        internal void ReportVanillaCollision(string key)
        {
            if (!texts.ContainsKey(key))
            {
                return;
            }

            lock (reportedCollisions)
            {
                if (!reportedCollisions.Add(key))
                {
                    return;
                }
            }

            Plugin.Logger?.LogWarning($"[CradleLoader] The localization key \"{key}\" also exists in the game's own text tables; the game's text is used. Rename the key (e.g. prefix it with your mod name).");
        }

        static string BareKey(string raw) => LocalizedString.TryGetKey(raw, out string key) ? key : raw;
    }
}
