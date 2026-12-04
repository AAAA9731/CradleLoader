using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CradleLoader.Addons.Authoring
{
    public static class AddonFormatVersion
    {
        public const int Current = 1;
    }

    public enum AddonDocumentKind
    {
        Item,
        Plugin,
        Skill,
    }

    /// <summary>技能列在游戏技能菜单的哪个分页（原版 <c>SkillManager.SKILL_CTG</c> 的前五个）。</summary>
    public enum AddonSkillTab
    {
        Attack,
        Magic,
        Defense,
        HP,
        MP,
    }

    /// <summary>触发键的组合修饰键，按位组合。</summary>
    [Flags]
    public enum AddonKeyModifiers
    {
        None = 0,
        Ctrl = 1,
        Shift = 2,
        Alt = 4,
    }

    /// <summary>
    /// 技能的触发键：组合里的键全部按住的那一刻，技能的 OnTrigger 触发一次。几个键用 <c>+</c> 连，大小写有区别，空串表示被动技能。
    /// <list type="bullet">
    /// <item>游戏按键：小写，和原版文本里 <c>&lt;key z/&gt;</c> 的名字一样（<c>z x c a s d lsh ta ba la ra</c>，方向为上下左右）。跟随玩家的按键设置，手柄也能用。</item>
    /// <item>键盘按键：Input System 的键名，见 <see cref="AddonSkillKeys.All"/>，可以写几个，如 <c>E+Q</c>。</item>
    /// </list>
    /// <c>Ctrl</c>、<c>Shift</c>、<c>Alt</c> 需要至少一个键盘按键，按下的修饰键要和写的完全一致。两类可以混用，如 <c>ba+Ctrl+G</c>。
    /// 编辑器录键用 <see cref="AddonSkillKeys.TryFromPressed"/>：按下的键都有游戏按键时录成游戏按键，否则整组录成键盘按键。
    /// </summary>
    public static class AddonSkillKeys
    {
        /// <summary>能用作键盘按键的键名，按规范写法的顺序排列。</summary>
        public static readonly string[] All = BuildAll();

        /// <summary>游戏按键，按规范写法的顺序排列。</summary>
        public static readonly string[] GameButtons = { "lsh", "ta", "ba", "la", "ra", "z", "x", "c", "a", "s", "d" };

        public static bool IsValidOptional(string value) =>
            string.IsNullOrWhiteSpace(value) || TryParse(value, out _, out _, out _);

        /// <summary>
        /// 拆成游戏按键、修饰键和键盘按键。空段、重复、不认识的名字，或只有修饰键时返回 false，三个输出都是空。
        /// 大小写有区别：<c>a</c> 是游戏按键 A，<c>A</c> 是键盘的 A 键。
        /// </summary>
        public static bool TryParse(string value, out string[] gameButtons, out AddonKeyModifiers modifiers, out string[] keys)
        {
            gameButtons = Array.Empty<string>();
            modifiers = AddonKeyModifiers.None;
            keys = Array.Empty<string>();

            string text = (value ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return false;
            }

            var seen = new List<string>();
            var buttonList = new List<string>();
            var keyList = new List<string>();
            AddonKeyModifiers modifierSet = AddonKeyModifiers.None;
            foreach (string raw in text.Split('+'))
            {
                string part = raw.Trim();
                if (part.Length == 0 || seen.Contains(part))
                {
                    return false;
                }

                seen.Add(part);
                AddonKeyModifiers modifier = part switch
                {
                    "Ctrl" => AddonKeyModifiers.Ctrl,
                    "Shift" => AddonKeyModifiers.Shift,
                    "Alt" => AddonKeyModifiers.Alt,
                    _ => AddonKeyModifiers.None,
                };
                if (modifier != AddonKeyModifiers.None)
                {
                    modifierSet |= modifier;
                }
                else if (Array.IndexOf(GameButtons, part) >= 0)
                {
                    buttonList.Add(part);
                }
                else if (Array.IndexOf(All, part) >= 0)
                {
                    keyList.Add(part);
                }
                else
                {
                    return false;
                }
            }

            if (buttonList.Count == 0 && keyList.Count == 0)
            {
                return false;
            }

            if (modifierSet != AddonKeyModifiers.None && keyList.Count == 0)
            {
                return false;
            }

            buttonList.Sort((left, right) => Array.IndexOf(GameButtons, left) - Array.IndexOf(GameButtons, right));
            keyList.Sort((left, right) => Array.IndexOf(All, left) - Array.IndexOf(All, right));
            gameButtons = buttonList.ToArray();
            modifiers = modifierSet;
            keys = keyList.ToArray();
            return true;
        }

        /// <summary>
        /// 按规范写法拼起来：游戏按键在前，然后是 Ctrl、Shift、Alt 和键盘按键。没有键盘按键时修饰键不写；什么都没有时为空串。
        /// 不认识的名字忽略。
        /// </summary>
        public static string Compose(IEnumerable<string> gameButtons, AddonKeyModifiers modifiers, IEnumerable<string> keys)
        {
            var parts = new List<string>();
            foreach (string button in GameButtons)
            {
                if (gameButtons != null && gameButtons.Contains(button))
                {
                    parts.Add(button);
                }
            }

            var keyParts = new List<string>();
            if (keys != null)
            {
                foreach (string key in All)
                {
                    if (keys.Contains(key))
                    {
                        keyParts.Add(key);
                    }
                }
            }

            if (keyParts.Count > 0)
            {
                AppendModifiers(parts, modifiers);
                parts.AddRange(keyParts);
            }

            return string.Join("+", parts);
        }

        /// <summary>游戏默认键位下，这个键盘键对应的游戏按键；没有时为空串。</summary>
        public static string DefaultGameButton(string key) => key switch
        {
            "Z" => "z",
            "X" => "x",
            "C" => "c",
            "A" => "a",
            "S" => "s",
            "D" => "d",
            "LeftShift" => "lsh",
            "UpArrow" => "ta",
            "DownArrow" => "ba",
            "LeftArrow" => "la",
            "RightArrow" => "ra",
            _ => string.Empty,
        };

        /// <summary>
        /// 把录到的按键（Input System 的键名，左右修饰键都算）拼成写法，编辑器的录键用它。
        /// 按下的键都有游戏按键（见 <see cref="DefaultGameButton"/>）时录成游戏按键；否则整组录成键盘按键。
        /// 失败时返回 false，<paramref name="error"/> 是给模组作者看的提示。
        /// </summary>
        public static bool TryFromPressed(IEnumerable<string> pressed, out string spec, out string error)
        {
            spec = string.Empty;
            error = string.Empty;
            string[] names = pressed == null ? Array.Empty<string>() : pressed.ToArray();
            if (names.Length == 0)
            {
                error = "No keys were pressed.";
                return false;
            }

            string[] buttons = names.Select(DefaultGameButton).ToArray();
            if (Array.TrueForAll(buttons, button => button.Length > 0))
            {
                spec = Compose(buttons, AddonKeyModifiers.None, Array.Empty<string>());
                return true;
            }

            AddonKeyModifiers modifierSet = AddonKeyModifiers.None;
            var keyList = new List<string>();
            foreach (string name in names)
            {
                switch (name)
                {
                    case "LeftCtrl":
                    case "RightCtrl":
                        modifierSet |= AddonKeyModifiers.Ctrl;
                        break;
                    case "LeftShift":
                    case "RightShift":
                        modifierSet |= AddonKeyModifiers.Shift;
                        break;
                    case "LeftAlt":
                    case "RightAlt":
                        modifierSet |= AddonKeyModifiers.Alt;
                        break;
                    default:
                        if (Array.IndexOf(All, name) < 0)
                        {
                            error = KeyLabel(name) + " can't be used in a trigger.";
                            return false;
                        }

                        keyList.Add(name);
                        break;
                }
            }

            if (keyList.Count == 0)
            {
                error = "Ctrl, Shift and Alt need another key with them.";
                return false;
            }

            spec = Compose(Array.Empty<string>(), modifierSet, keyList);
            return true;
        }

        /// <summary>编辑器里显示的样子：<c>ba+z</c> → ↓ + Z，<c>Ctrl+Digit1</c> → Ctrl + 1。写法不对时原样返回。</summary>
        public static string Display(string value) => Render(value, " + ", ButtonLabel, KeyLabel);

        /// <summary>
        /// 原版技能菜单操作说明栏的写法：游戏按键写成 <c>&lt;key z/&gt;</c> 标签（原版按玩家的按键设置画图标），键盘按键写字。写法不对时原样返回。
        /// </summary>
        public static string GameText(string value) => Render(value, "+", button => "<key " + button + "/>", KeyLabel);

        /// <summary>游戏按键在编辑器里的名字。</summary>
        public static string ButtonLabel(string button) => button switch
        {
            "lsh" => "LShift",
            "ta" => "↑",
            "ba" => "↓",
            "la" => "←",
            "ra" => "→",
            _ => button.ToUpperInvariant(),
        };

        /// <summary>键盘按键的显示名，如 <c>Digit1</c> → 1、<c>UpArrow</c> → ↑；没有专门写法的原样返回。</summary>
        public static string KeyLabel(string key)
        {
            if (key.Length == 6 && key.StartsWith("Digit", StringComparison.Ordinal) && char.IsDigit(key[5]))
            {
                return key.Substring(5);
            }

            if (key.Length == 7 && key.StartsWith("Numpad", StringComparison.Ordinal) && char.IsDigit(key[6]))
            {
                return "Num " + key.Substring(6);
            }

            return key switch
            {
                "NumpadPlus" => "Num +",
                "NumpadMinus" => "Num -",
                "NumpadMultiply" => "Num *",
                "NumpadDivide" => "Num /",
                "NumpadPeriod" => "Num .",
                "NumpadEnter" => "Num Enter",
                "UpArrow" => "↑",
                "DownArrow" => "↓",
                "LeftArrow" => "←",
                "RightArrow" => "→",
                "Backquote" => "`",
                "Minus" => "-",
                "Equals" => "=",
                "LeftBracket" => "[",
                "RightBracket" => "]",
                "Backslash" => "\\",
                "Semicolon" => ";",
                "Quote" => "'",
                "Comma" => ",",
                "Period" => ".",
                "Slash" => "/",
                "PageUp" => "Page Up",
                "PageDown" => "Page Down",
                _ => key,
            };
        }

        private static string Render(string value, string separator, Func<string, string> buttonText, Func<string, string> keyText)
        {
            if (!TryParse(value, out string[] buttons, out AddonKeyModifiers modifiers, out string[] keys))
            {
                return value ?? string.Empty;
            }

            var parts = new List<string>();
            foreach (string button in buttons)
            {
                parts.Add(buttonText(button));
            }

            AppendModifiers(parts, modifiers);
            foreach (string key in keys)
            {
                parts.Add(keyText(key));
            }

            return string.Join(separator, parts);
        }

        private static void AppendModifiers(List<string> parts, AddonKeyModifiers modifiers)
        {
            if ((modifiers & AddonKeyModifiers.Ctrl) != 0)
            {
                parts.Add("Ctrl");
            }

            if ((modifiers & AddonKeyModifiers.Shift) != 0)
            {
                parts.Add("Shift");
            }

            if ((modifiers & AddonKeyModifiers.Alt) != 0)
            {
                parts.Add("Alt");
            }
        }

        private static string[] BuildAll()
        {
            var keys = new List<string>();
            for (char c = 'A'; c <= 'Z'; c++)
            {
                keys.Add(c.ToString());
            }

            for (int i = 1; i <= 10; i++)
            {
                keys.Add("Digit" + (i % 10));
            }

            for (int i = 1; i <= 12; i++)
            {
                keys.Add("F" + i);
            }

            for (int i = 0; i <= 9; i++)
            {
                keys.Add("Numpad" + i);
            }

            keys.AddRange(new[]
            {
                "NumpadPlus", "NumpadMinus", "NumpadMultiply", "NumpadDivide", "NumpadPeriod", "NumpadEnter",
                "Space", "Enter", "Tab", "Backspace", "Insert", "Delete", "Home", "End", "PageUp", "PageDown",
                "UpArrow", "DownArrow", "LeftArrow", "RightArrow",
                "Backquote", "Minus", "Equals", "LeftBracket", "RightBracket", "Backslash", "Semicolon", "Quote", "Comma", "Period", "Slash",
            });

            return keys.ToArray();
        }
    }

    /// <summary>技能什么时候解锁。</summary>
    public enum AddonSkillUnlockPolicy
    {
        /// <summary>获得所属物品时。</summary>
        OwnItem,

        /// <summary>所属物品使用成功时。</summary>
        ConsumeOwnerItem,

        /// <summary>只由代码调 <c>CLAddonsAPI.SetSkillObtained</c>。</summary>
        External,
    }

    public sealed class AddonFormatException : Exception
    {
        public AddonFormatException(string message) : base(message) { }

        public AddonFormatException(string message, Exception innerException)
            : base(message, innerException) { }
    }

    /// <summary>物品颜色：<c>#RRGGBB</c> 或 <c>#AARRGGBB</c>，空串表示用原版按图标给的颜色。</summary>
    public static class AddonColor
    {
        public static bool IsValidOptional(string value) =>
            string.IsNullOrWhiteSpace(value) || TryParse(value, out _);

        /// <summary>解析成 0xAARRGGBB；只写 6 位时不透明。</summary>
        public static bool TryParse(string value, out uint argb)
        {
            argb = 0;
            string text = (value ?? string.Empty).Trim();
            if (text.StartsWith("#", StringComparison.Ordinal))
            {
                text = text.Substring(1);
            }

            if ((text.Length != 6 && text.Length != 8) ||
                !uint.TryParse(text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out uint parsed))
            {
                return false;
            }

            argb = text.Length == 6 ? 0xFF000000u | parsed : parsed;
            return true;
        }
    }

    /// <summary>只依赖 BCL，CradleToolkit 通过源码链接复用这一份规则。</summary>
    public static class AddonIdentifier
    {
        private static readonly Regex StableId = new Regex(
            "^[a-z][a-z0-9]*(?:[._/-][a-z0-9]+)+$",
            RegexOptions.CultureInvariant);

        /// <summary>C# 关键字（不能直接当类名、命名空间的一段）。</summary>
        private static readonly System.Collections.Generic.HashSet<string> Keywords = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal)
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
            "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
            "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
            "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
            "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
            "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
            "using", "virtual", "void", "volatile", "while",
        };

        public static bool IsValidId(string value) =>
            !string.IsNullOrWhiteSpace(value) && StableId.IsMatch(value);

        /// <summary>
        /// C# 标识符：字母（含中文等 Unicode 字母）或下划线开头，后面是字母、数字、下划线和组合字符，不是关键字。
        /// 和编译器的规则一致，VS 按文件夹名给的命名空间（如 <c>MyMod.物品</c>）也认。
        /// </summary>
        public static bool IsValidName(string value)
        {
            if (string.IsNullOrEmpty(value) || Keywords.Contains(value))
            {
                return false;
            }

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                System.Globalization.UnicodeCategory category = char.GetUnicodeCategory(c);
                bool letter = category is System.Globalization.UnicodeCategory.UppercaseLetter
                    or System.Globalization.UnicodeCategory.LowercaseLetter
                    or System.Globalization.UnicodeCategory.TitlecaseLetter
                    or System.Globalization.UnicodeCategory.ModifierLetter
                    or System.Globalization.UnicodeCategory.OtherLetter
                    or System.Globalization.UnicodeCategory.LetterNumber;
                bool part = letter || c == '_' || category is System.Globalization.UnicodeCategory.DecimalDigitNumber
                    or System.Globalization.UnicodeCategory.ConnectorPunctuation
                    or System.Globalization.UnicodeCategory.NonSpacingMark
                    or System.Globalization.UnicodeCategory.SpacingCombiningMark
                    or System.Globalization.UnicodeCategory.Format;
                if (i == 0 ? !(letter || c == '_') : !part)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool IsValidNamespace(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string[] parts = value.Split('.');
            foreach (string part in parts)
            {
                if (!IsValidName(part))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
