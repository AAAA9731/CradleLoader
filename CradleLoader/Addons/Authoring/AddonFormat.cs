using System;
using System.Collections.Generic;
using System.Globalization;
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

    /// <summary>
    /// 物品的种类：普通物品；魔法杖（进入原版的法杖表，可以装备）；手雷（投掷，见 <see cref="AddonGrenadeTypes"/>）；
    /// 宝箱（开箱随机出一件奖品，见 <see cref="AddonChestPrizes"/>）；食物（吃或喝，见 <see cref="AddonFoodEffects"/>）。
    /// </summary>
    public enum AddonItemKind
    {
        /// <summary>普通物品。</summary>
        Item,
        /// <summary>魔法杖，进入原版的法杖表，可以装备。</summary>
        Staff,
        /// <summary>手雷，像原版手雷一样投掷。</summary>
        Grenade,
        /// <summary>宝箱，开箱时随机出一件奖品。</summary>
        Chest,
        /// <summary>食物，吃或喝下去，效果经原版的胃结算。</summary>
        Food,
    }

    /// <summary>技能列在游戏技能菜单的哪个分页（原版 <c>SkillManager.SKILL_CTG</c> 的前五个）。</summary>
    public enum AddonSkillTab
    {
        /// <summary>攻击分页，默认值。</summary>
        Attack,
        /// <summary>魔法分页。</summary>
        Magic,
        /// <summary>防御分页。</summary>
        Defense,
        /// <summary>HP 分页。</summary>
        HP,
        /// <summary>MP 分页。</summary>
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

    /// <summary>法杖图片模板的尺寸：3 列 4 行的格子，每格一层杖图（同一角度的多层各占一格），默认杖的图在格子正中。</summary>
    public static class AddonStaffTemplate
    {
        public const int CellWidth = 137;
        public const int CellHeight = 47;
        public const int Columns = 3;
        public const int Rows = 4;
        public const int Width = CellWidth * Columns;   // 411
        public const int Height = CellHeight * Rows;    // 188
    }

    /// <summary>
    /// 一个或两个非负数：品质 0 和品质 4 的值，写一个数时各品质相同。法杖属性和手雷数值共用这套写法。
    /// </summary>
    public static class AddonGradeValues
    {
        /// <summary>
        /// 解析 <c>1</c> 或 <c>1 1.4</c>：一个或两个有限的非负数，用空格分开。空白得到空数组。
        /// </summary>
        public static bool TryParse(string text, out float[] values)
        {
            values = Array.Empty<float>();
            string[] pieces = (text ?? string.Empty).Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (pieces.Length == 0)
            {
                return true;
            }

            if (pieces.Length > 2)
            {
                return false;
            }

            var parsed = new float[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                if (!float.TryParse(pieces[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float number) ||
                    float.IsNaN(number) || float.IsInfinity(number) || number < 0)
                {
                    return false;
                }

                parsed[i] = number;
            }

            values = parsed;
            return true;
        }

        /// <summary>写成 <c>1 1.4</c>：不变文化，<c>R</c> 格式，数之间用一个空格。null 和空集合得到空串。</summary>
        public static string Format(IReadOnlyList<float> values)
        {
            if (values == null)
            {
                return string.Empty;
            }

            var parts = new List<string>(values.Count);
            foreach (float value in values)
            {
                parts.Add(value.ToString("R", CultureInfo.InvariantCulture));
            }

            return string.Join(" ", parts);
        }
    }

    /// <summary>法杖的一项属性，对应原版 <c>CaneManager.CaneItem</c> 的一个字段。不可变。</summary>
    public sealed class AddonStaffStat
    {
        internal AddonStaffStat(string name, string gameField, string label, string defaultValue, bool advanced)
        {
            Name = name;
            GameField = gameField;
            Label = label;
            Default = defaultValue;
            Advanced = advanced;
        }

        /// <summary>XML 属性名，如 <c>NearPower</c>。</summary>
        public string Name { get; }

        /// <summary>原版 <c>CaneManager.CaneItem</c> 的字段名，如 <c>near_power</c>。</summary>
        public string GameField { get; }

        /// <summary>英文显示名；原版有名字的沿用原版的名字。</summary>
        public string Label { get; }

        /// <summary>默认法杖的数值文字，如 <c>1 1.4</c>；空串表示 1。</summary>
        public string Default { get; }

        /// <summary>是否为高级属性。</summary>
        public bool Advanced { get; }
    }

    /// <summary>
    /// 法杖的属性表，以及数值、颜色和光效路径的解析与拼写。数值是一个或两个非负数，两个数分别是品质 0 和品质 4 的值。
    /// </summary>
    public static class AddonStaffStats
    {
        /// <summary>原版充能光效的颜色（淡青色）。用这个颜色且不写 GlowPath 时，光效与原版完全一样。</summary>
        public const string DefaultColor = "#BAF4FF";

        /// <summary>全部属性，顺序同写进 XML 时的顺序。</summary>
        public static readonly AddonStaffStat[] All =
        {
            new AddonStaffStat("NearPower", "near_power", "Short-range", "1 1.4", false),
            new AddonStaffStat("FarPower", "far_power", "Long-range", "1 1.6", false),
            new AddonStaffStat("NearReach", "near_reach", "Reach", "1", false),
            new AddonStaffStat("NearPunchSpeed", "near_punch_speed", "Swing speed", "", false),
            new AddonStaffStat("CastSpeed", "castspeed", "Cast speed", "1 1.24", false),
            new AddonStaffStat("LockonPower", "lockon_power", "Lock on", "1 1.4", false),
            new AddonStaffStat("Stability", "stability", "Retention", "1 1.52", false),
            new AddonStaffStat("MpUseRatio", "mp_use_ratio", "Efficiency", "1 1.2", false),
            new AddonStaffStat("Neutral", "neutral", "Balance", "1 1.2", false),
            new AddonStaffStat("NearShotgunPower", "near_shotgun_power", "Shotgun power", "1 1.4", true),
            new AddonStaffStat("ManaSplashRatio", "mana_splash_ratio", "Mana scatter", "", true),
            new AddonStaffStat("DrainAfterLock", "drain_after_lock", "Mana absorb lock", "1 1.5", true),
            new AddonStaffStat("CastSpeedOverhold", "castspeed_overhold", "Cast speed when MP is depleted", "", true),
            new AddonStaffStat("MagicPrepareSpeed", "magic_prepare_speed", "Spell wind-up speed", "", true),
        };

        private const string PathCommands = "MmLlHhVvCcQqZz";

        private static readonly Regex GlowNumber = new Regex(
            @"\G[+-]?(?:[0-9]+\.?[0-9]*|\.[0-9]+)(?:[eE][+-]?[0-9]+)?",
            RegexOptions.CultureInvariant);

        /// <summary>按 XML 属性名查找，不认识时返回 null。</summary>
        public static AddonStaffStat Find(string name) => All.FirstOrDefault(stat => stat.Name == name);

        /// <summary>解析数值文字，规则见 <see cref="AddonGradeValues.TryParse"/>；空白得到空数组，表示 ×1。</summary>
        public static bool TryParseValue(string text, out float[] values) => AddonGradeValues.TryParse(text, out values);

        /// <summary>写成数值文字，见 <see cref="AddonGradeValues.Format"/>。</summary>
        public static string FormatValue(IReadOnlyList<float> values) => AddonGradeValues.Format(values);

        /// <summary>
        /// 解析 <c>NearPower=1 1.4;FarPower=1 1.6</c>。名字必须已知且不重复，数值按 <see cref="TryParseValue"/> 解析。
        /// 空串得到空字典；数值为空的项跳过，即 ×1。
        /// </summary>
        public static bool TryParseStats(string text, out Dictionary<string, float[]> stats)
        {
            stats = new Dictionary<string, float[]>(StringComparer.Ordinal);
            var result = new Dictionary<string, float[]>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string raw in (text ?? string.Empty).Split(';'))
            {
                string part = raw.Trim();
                if (part.Length == 0)
                {
                    continue;
                }

                int equals = part.IndexOf('=');
                if (equals < 0)
                {
                    return false;
                }

                string name = part.Substring(0, equals).Trim();
                if (Find(name) == null || !seen.Add(name))
                {
                    return false;
                }

                if (!TryParseValue(part.Substring(equals + 1), out float[] values))
                {
                    return false;
                }

                if (values.Length > 0)
                {
                    result[name] = values;
                }
            }

            stats = result;
            return true;
        }

        /// <summary>写成 <c>Name=value;…</c>，按 <see cref="All"/> 的顺序；空值和不认识的名字丢掉。</summary>
        public static string ComposeStats(IEnumerable<KeyValuePair<string, string>> stats)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            if (stats != null)
            {
                foreach (KeyValuePair<string, string> pair in stats)
                {
                    if (pair.Key != null)
                    {
                        values[pair.Key] = (pair.Value ?? string.Empty).Trim();
                    }
                }
            }

            var parts = new List<string>();
            foreach (AddonStaffStat stat in All)
            {
                if (values.TryGetValue(stat.Name, out string value) && value.Length > 0)
                {
                    parts.Add(stat.Name + "=" + value);
                }
            }

            return string.Join(";", parts);
        }

        /// <summary>
        /// 光效形状：SVG 式路径，坐标是相对法杖头的像素，y 向下。命令 <c>M m L l H h V v C c Q q Z z</c>，
        /// 数字用逗号或空格分开，必须以 <c>M</c> 或 <c>m</c> 开头。空串（或只有空白）合法，表示原版的圆形光效。
        /// </summary>
        public static bool TryParseGlowPath(string path, out string error) => TryFlattenGlowPath(path, out _, out error);

        /// <summary>
        /// 把光效路径展开成多边形：每个子路径一个数组 <c>x0,y0,x1,y1,…</c>，单位像素，y 向下。
        /// 每条 C 拆成 12 段，每条 Q 拆成 8 段；子路径自动闭合，少于 3 个点的丢弃。空串得到空列表。
        /// 语法错误时返回 false，<paramref name="polygons"/> 为空列表。
        /// </summary>
        public static bool TryFlattenGlowPath(string path, out List<float[]> polygons, out string error)
        {
            polygons = new List<float[]>();
            error = string.Empty;
            string text = path ?? string.Empty;
            int pos = SkipPathSeparators(text, 0);
            if (pos == text.Length)
            {
                return true;
            }

            if (text[pos] != 'M' && text[pos] != 'm')
            {
                error = "Glow path must start with M or m.";
                return false;
            }

            var builder = new GlowPathBuilder();
            char command = '\0';
            var args = new List<float>();
            while (pos < text.Length)
            {
                char c = text[pos];
                if (PathCommands.IndexOf(c) >= 0)
                {
                    if (command != '\0')
                    {
                        if (!CompletesArguments(command, args.Count))
                        {
                            error = "Command '" + command + "' in glow path needs groups of " + ArgumentCount(command) + " numbers.";
                            return false;
                        }

                        builder.Apply(command, args);
                    }

                    command = c;
                    args.Clear();
                    pos++;
                }
                else
                {
                    Match number = GlowNumber.Match(text, pos);
                    if (!number.Success)
                    {
                        error = "Unexpected '" + c + "' at position " + (pos + 1) + " in glow path.";
                        return false;
                    }

                    if (ArgumentCount(command) == 0)
                    {
                        error = "Z takes no numbers in glow path.";
                        return false;
                    }

                    if (!float.TryParse(number.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ||
                        float.IsNaN(value) || float.IsInfinity(value))
                    {
                        error = "Bad number '" + number.Value + "' in glow path.";
                        return false;
                    }

                    args.Add(value);
                    pos += number.Length;
                }

                pos = SkipPathSeparators(text, pos);
            }

            if (!CompletesArguments(command, args.Count))
            {
                error = "Command '" + command + "' in glow path needs groups of " + ArgumentCount(command) + " numbers.";
                return false;
            }

            builder.Apply(command, args);
            polygons = builder.Finish();
            return true;
        }

        /// <summary>把路径命令展开成子路径的点，只供 <see cref="TryFlattenGlowPath"/> 使用。</summary>
        private sealed class GlowPathBuilder
        {
            private readonly List<float[]> polygons = new List<float[]>();
            private readonly List<float> ring = new List<float>();
            private float x;
            private float y;
            private float startX;
            private float startY;

            /// <summary>
            /// 执行一条命令。多组参数依次处理，M 的第二组起按 L；相对坐标以每组开始时的当前点为原点。
            /// </summary>
            public void Apply(char command, IReadOnlyList<float> args)
            {
                char kind = char.ToUpperInvariant(command);
                if (kind == 'Z')
                {
                    Close();
                    return;
                }

                bool relative = char.IsLower(command);
                int arity = ArgumentCount(command);
                for (int i = 0; i < args.Count; i += arity)
                {
                    float ox = relative ? x : 0f;
                    float oy = relative ? y : 0f;
                    switch (kind)
                    {
                        case 'M':
                            if (i == 0)
                            {
                                MoveTo(ox + args[i], oy + args[i + 1]);
                            }
                            else
                            {
                                LineTo(ox + args[i], oy + args[i + 1]);
                            }

                            break;
                        case 'L':
                            LineTo(ox + args[i], oy + args[i + 1]);
                            break;
                        case 'H':
                            LineTo(ox + args[i], y);
                            break;
                        case 'V':
                            LineTo(x, oy + args[i]);
                            break;
                        case 'C':
                            CubicTo(ox + args[i], oy + args[i + 1], ox + args[i + 2], oy + args[i + 3], ox + args[i + 4], oy + args[i + 5]);
                            break;
                        case 'Q':
                            QuadTo(ox + args[i], oy + args[i + 1], ox + args[i + 2], oy + args[i + 3]);
                            break;
                    }
                }
            }

            /// <summary>结束最后一个子路径，返回全部多边形。</summary>
            public List<float[]> Finish()
            {
                FinishSubpath();
                return polygons;
            }

            private void MoveTo(float px, float py)
            {
                FinishSubpath();
                startX = px;
                startY = py;
                AddPoint(px, py);
            }

            private void LineTo(float px, float py) => AddPoint(px, py);

            /// <summary>三次贝塞尔拆成 12 段，依次加入每段的终点（不含起点）。</summary>
            private void CubicTo(float x1, float y1, float x2, float y2, float x3, float y3)
            {
                float x0 = x;
                float y0 = y;
                for (int k = 1; k <= 12; k++)
                {
                    float t = k / 12f;
                    float u = 1 - t;
                    float a = u * u * u;
                    float b = 3 * u * u * t;
                    float c = 3 * u * t * t;
                    float d = t * t * t;
                    AddPoint(a * x0 + b * x1 + c * x2 + d * x3, a * y0 + b * y1 + c * y2 + d * y3);
                }
            }

            /// <summary>二次贝塞尔拆成 8 段，依次加入每段的终点（不含起点）。</summary>
            private void QuadTo(float x1, float y1, float x2, float y2)
            {
                float x0 = x;
                float y0 = y;
                for (int k = 1; k <= 8; k++)
                {
                    float t = k / 8f;
                    float u = 1 - t;
                    AddPoint(u * u * x0 + 2 * u * t * x1 + t * t * x2, u * u * y0 + 2 * u * t * y1 + t * t * y2);
                }
            }

            /// <summary>闭合当前子路径，当前点回到起点。之后的绘制从起点开始新的子路径。</summary>
            private void Close()
            {
                FinishSubpath();
                AddPoint(startX, startY);
            }

            private void AddPoint(float px, float py)
            {
                ring.Add(px);
                ring.Add(py);
                x = px;
                y = py;
            }

            /// <summary>去掉和起点重复的末点；少于 3 个点的丢弃，否则写入 polygons。</summary>
            private void FinishSubpath()
            {
                int count = ring.Count;
                if (count >= 4 && ring[count - 2] == ring[0] && ring[count - 1] == ring[1])
                {
                    count -= 2;
                }

                if (count >= 6)
                {
                    var polygon = new float[count];
                    ring.CopyTo(0, polygon, 0, count);
                    polygons.Add(polygon);
                }

                ring.Clear();
            }
        }

        /// <summary>命令后面一组参数的个数：Z 为 0，H、V 为 1，C 为 6，Q 为 4，其余为 2。</summary>
        private static int ArgumentCount(char command) => char.ToUpperInvariant(command) switch
        {
            'Z' => 0,
            'H' or 'V' => 1,
            'Q' => 4,
            'C' => 6,
            _ => 2,
        };

        /// <summary>参数个数是一组的整数倍；Z 不带参数。</summary>
        private static bool CompletesArguments(char command, int count)
        {
            int arity = ArgumentCount(command);
            return arity == 0 ? count == 0 : count > 0 && count % arity == 0;
        }

        private static int SkipPathSeparators(string text, int pos)
        {
            while (pos < text.Length && (text[pos] == ',' || char.IsWhiteSpace(text[pos])))
            {
                pos++;
            }

            return pos;
        }
    }

    /// <summary>手雷的类型，对应原版的一种手雷。不可变。</summary>
    public sealed class AddonGrenadeType
    {
        internal AddonGrenadeType(string name, string label, string damage, string mpDamage, string radius)
        {
            Name = name;
            Label = label;
            Damage = damage;
            MpDamage = mpDamage;
            Radius = radius;
        }

        /// <summary>XML 里 <c>Type</c> 的值：<c>Fire</c>、<c>Stun</c> 或 <c>Magic</c>。</summary>
        public string Name { get; }

        /// <summary>英文名，即游戏里的物品名。</summary>
        public string Label { get; }

        /// <summary>默认的 HP 伤害文字（品质 0 和品质 4），如 <c>220 350</c>。</summary>
        public string Damage { get; }

        /// <summary>默认的 MP 伤害文字，如 <c>0</c>。</summary>
        public string MpDamage { get; }

        /// <summary>默认的爆炸半径文字，单位是格，如 <c>2.9 3.3</c>。</summary>
        public string Radius { get; }
    }

    /// <summary>
    /// 三种原版手雷：Fire 是 throw_bomb，Stun 是 throw_lightbomb，Magic 是 throw_magicbomb。
    /// </summary>
    public static class AddonGrenadeTypes
    {
        /// <summary>没写 <c>Type</c> 时用的类型。</summary>
        public const string DefaultType = "Fire";

        /// <summary>三种手雷，顺序为 Fire、Stun、Magic。</summary>
        public static readonly AddonGrenadeType[] All =
        {
            new AddonGrenadeType("Fire", "Grenade", "220 350", "0", "2.9 3.3"),
            new AddonGrenadeType("Stun", "Stun Grenade", "55 130", "0", "6.5 7.2"),
            new AddonGrenadeType("Magic", "Magic Grenade", "7 15", "6 17", "4.5 5.8"),
        };

        /// <summary>按 <c>Type</c> 查找（区分大小写），不认识时返回 null。</summary>
        public static AddonGrenadeType Find(string name) => All.FirstOrDefault(type => type.Name == name);
    }

    /// <summary>宝箱的一行奖品。不可变。</summary>
    public sealed class AddonChestPrize
    {
        /// <summary>新建一行宝箱奖品。</summary>
        public AddonChestPrize(string item, int count, int grade, int weight)
        {
            Item = item;
            Count = count;
            Grade = grade;
            Weight = weight;
        }

        /// <summary>游戏物品的 key（如 <c>fruit_apple0</c>），或 Addons 物品的 id。</summary>
        public string Item { get; }

        /// <summary>个数，1 到 99。</summary>
        public int Count { get; }

        /// <summary>品质，0 到 4。</summary>
        public int Grade { get; }

        /// <summary>权重，1 到 99，即这一行在奖品表里重复的行数。</summary>
        public int Weight { get; }
    }

    /// <summary>
    /// 宝箱的奖品表，写成 <c>item[:count[:grade[:weight]]]|…</c>，如 <c>fruit_apple0:2:0:3|mymod.berry:1:2:1</c>。
    /// 缺省的个数为 1、品质为 0、权重为 1。
    /// </summary>
    public static class AddonChestPrizes
    {
        public const string DefaultColor = "#C8A060";

        private static readonly Regex PrizeItem = new Regex("^[A-Za-z0-9_./\\-]+$", RegexOptions.CultureInvariant);

        /// <summary>
        /// 解析奖品表。空串得到空列表；空段跳过，每段各部分两边的空白忽略，空的部分取缺省值。
        /// 格式不对时返回 false，<paramref name="error"/> 是英文说明，列表为空。
        /// </summary>
        public static bool TryParse(string text, out List<AddonChestPrize> prizes, out string error)
        {
            prizes = new List<AddonChestPrize>();
            error = string.Empty;
            string value = (text ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                return true;
            }

            foreach (string raw in value.Split('|'))
            {
                string segment = raw.Trim();
                if (segment.Length == 0)
                {
                    continue;
                }

                string[] parts = segment.Split(':');
                if (parts.Length > 4)
                {
                    return Invalid(segment, "use item:count:grade:weight.", out prizes, out error);
                }

                string item = parts[0].Trim();
                if (item.Length == 0)
                {
                    return Invalid(segment, "missing item.", out prizes, out error);
                }

                if (!PrizeItem.IsMatch(item))
                {
                    return Invalid(segment, "item may use only letters, digits, _ . / -.", out prizes, out error);
                }

                if (!TryNumber(parts, 1, 1, 1, 99, out int count))
                {
                    return Invalid(segment, "count must be 1 to 99.", out prizes, out error);
                }

                if (!TryNumber(parts, 2, 0, 0, 4, out int grade))
                {
                    return Invalid(segment, "grade must be 0 to 4.", out prizes, out error);
                }

                if (!TryNumber(parts, 3, 1, 1, 99, out int weight))
                {
                    return Invalid(segment, "weight must be 1 to 99.", out prizes, out error);
                }

                prizes.Add(new AddonChestPrize(item, count, grade, weight));
            }

            return true;
        }

        /// <summary>写成 <c>item:count:grade:weight</c>，四项都写，用 <c>|</c> 连。</summary>
        public static string Compose(IEnumerable<AddonChestPrize> prizes)
        {
            if (prizes == null)
            {
                return string.Empty;
            }

            return string.Join("|", prizes.Select(prize =>
                prize.Item + ":" +
                prize.Count.ToString(CultureInfo.InvariantCulture) + ":" +
                prize.Grade.ToString(CultureInfo.InvariantCulture) + ":" +
                prize.Weight.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>缺省（空部分）时取 fallback；写了但不是 min 到 max 的整数时返回 false。</summary>
        private static bool TryNumber(string[] parts, int index, int fallback, int min, int max, out int value)
        {
            value = fallback;
            if (index >= parts.Length || parts[index].Trim().Length == 0)
            {
                return true;
            }

            return int.TryParse(parts[index].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
                value >= min && value <= max;
        }

        private static bool Invalid(string segment, string reason, out List<AddonChestPrize> prizes, out string error)
        {
            prizes = new List<AddonChestPrize>();
            error = "Prize '" + segment + "': " + reason;
            return false;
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

    /// <summary>
    /// 物品使用效果和烹饪效果的名字表，与原版物品表的字段对应（VALUE、VALUE2、VALUE3、SER_CURE、SER_APPLY、RECIPEINFO）。
    /// </summary>
    public static class AddonItemEffects
    {
        /// <summary>未写 GradeMultiplier 时的倍率：最高品质（grade 4）时数值为品质 0 的这么多倍。</summary>
        public const float DefaultGradeMultiplier = 3f;

        /// <summary>状态名（用于 Cure 和 Apply）和英文显示名。原版按 64 位读取状态位，这里列出的状态都能写入。</summary>
        public static readonly KeyValuePair<string, string>[] Statuses =
        {
            Pair("CONFUSE", "Confusion"),
            Pair("POISON", "Poison"),
            Pair("PARALYSIS", "Paralysis"),
            Pair("BURNED", "Burning"),
            Pair("SHIELD_BREAK", "Shield Break"),
            Pair("SLEEP", "Sleep"),
            Pair("JAMMING", "Empty-headed"),
            Pair("FROZEN", "Frozen"),
            Pair("DRUNK", "Woozy"),
            Pair("STONE", "Stiff"),
            Pair("WEB_TRAPPED", "Sticky"),
            Pair("ATK_UP", "Attack up"),
            Pair("DEF_UP", "Defense up"),
            Pair("ATK_DOWN", "Attack down"),
            Pair("DEF_DOWN", "Defense down"),
            Pair("SEXERCISE", "Aroused"),
        };

        /// <summary>食材类型（RECIPEINFO 的第一项）和英文显示名。</summary>
        public static readonly KeyValuePair<string, string>[] CookingTypes =
        {
            Pair("WHEAT", "Grains"),
            Pair("VEGI", "Vegetable"),
            Pair("MEAT", "Meat"),
            Pair("FISH", "Seafood"),
            Pair("FRUIT", "Fruit"),
            Pair("MUSH", "Mushroom"),
            Pair("EGG", "Egg"),
            Pair("WATER", "Water"),
            Pair("FLOWER", "Flower"),
            Pair("SEASONING", "Seasoning"),
            Pair("HERB", "Herb"),
            Pair("OTHER", "Other"),
            Pair("CRAFTMATERIAL", "Crafting"),
            Pair("JEWEL", "Minerals"),
            Pair("ENEMY", "Monster drop"),
            Pair("CUSHION", "Cushioning"),
            Pair("BEAN", "Bean"),
            Pair("MILK", "Milk"),
        };

        /// <summary>料理效果（RECIPEINFO 的效果部分）和英文显示名。</summary>
        public static readonly KeyValuePair<string, string>[] CookingEffects =
        {
            Pair("MAXHP", "Max HP"),
            Pair("MAXMP", "Max MP"),
            Pair("MANA_NEUTRAL", "Less mana from magic attacks will be absorbed by the enemy"),
            Pair("SHIELD_ENPOWER", "Shield strength"),
            Pair("ATK", "Physical Power"),
            Pair("ATK_MAGIC", "Spell Power"),
            Pair("ATK_MAGIC_OVERSPELL", "Spell power when out of mana"),
            Pair("PUNCH_DRAIN", "Stealable mana generated from weak attacks"),
            Pair("EVADE_NODAM_EXTEND", "Extend invincibility time of dodges"),
            Pair("ARREST_HPDAMAGE_REDUCE", "HP damage when restrained"),
            Pair("ARREST_MPDAMAGE_REDUCE", "MP damage when restrained"),
            Pair("SMOKE_RESIST", "Smoke resistance"),
            Pair("ARREST_ESCAPE", "Struggle efficacy"),
            Pair("FIRE_DAMAGE_REDUCE", "Fire resistance"),
            Pair("ELEC_DAMAGE_REDUCE", "Thunder resistance"),
            Pair("SER_FAST", "Abnormal status duration"),
            Pair("SINK_REDUCE", "Clumsiness"),
            Pair("CHANT_SPEED_OVERHOLD", "Casting speed when MP is depleted"),
            Pair("REEL_SPEED", "Rolling speed of chest reels"),
            Pair("SER_RESIST", "Ailment resistance"),
            Pair("LOST_MP_WHEN_CHANTING", "Mana lost when taking damage during chanting"),
            Pair("CHANT_SPEED", "Casting speed"),
            Pair("MP_GAZE_RESIST", "MP Gauge sturdiness"),
            Pair("FROZEN_DAMAGE_REDUCE", "Freeze resistance"),
            Pair("SLEEP_RESIST", "Sleep Resistance"),
            Pair("ITEMDROP_RATIO", "Item drop chance"),
        };

        /// <summary>表里的英文名；表里没有时返回名字本身。</summary>
        public static string Label(KeyValuePair<string, string>[] table, string name)
        {
            foreach (KeyValuePair<string, string> pair in table)
            {
                if (pair.Key == name)
                {
                    return pair.Value;
                }
            }

            return name;
        }

        /// <summary>表里的名字，按表的顺序。</summary>
        public static string[] Names(KeyValuePair<string, string>[] table) =>
            table.Select(pair => pair.Key).ToArray();

        /// <summary>
        /// 解析 <c>|</c> 连接的名字，两边的空白忽略。空串得到空数组；名字不在 <paramref name="allowed"/> 里或重复时返回 false。
        /// 结果按 <paramref name="allowed"/> 的顺序。
        /// </summary>
        public static bool TryParseList(string value, IReadOnlyList<string> allowed, out string[] names)
        {
            names = Array.Empty<string>();
            string text = (value ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return true;
            }

            var chosen = new List<string>();
            foreach (string raw in text.Split('|'))
            {
                string part = raw.Trim();
                if (!allowed.Contains(part) || chosen.Contains(part))
                {
                    return false;
                }

                chosen.Add(part);
            }

            names = allowed.Where(name => chosen.Contains(name)).ToArray();
            return true;
        }

        /// <summary>按 <paramref name="allowed"/> 的顺序用 <c>|</c> 连起来；不在 allowed 里的名字丢掉。</summary>
        public static string ComposeList(IEnumerable<string> names, IReadOnlyList<string> allowed)
        {
            var chosen = names == null ? new List<string>() : new List<string>(names);
            return string.Join("|", allowed.Where(name => chosen.Contains(name)));
        }

        /// <summary>
        /// 解析 <c>MAXHP:45|ATK_MAGIC:40</c>。名字取自 <see cref="CookingEffects"/>，数值是 0–1000 的整数。
        /// 空串得到空数组；格式不对、名字不认识或重复时返回 false。结果保持写的顺序。
        /// </summary>
        public static bool TryParseCookingEffects(string value, out KeyValuePair<string, int>[] effects)
        {
            effects = Array.Empty<KeyValuePair<string, int>>();
            string text = (value ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return true;
            }

            string[] names = Names(CookingEffects);
            var parsed = new List<KeyValuePair<string, int>>();
            foreach (string raw in text.Split('|'))
            {
                string[] pieces = raw.Split(':');
                if (pieces.Length != 2)
                {
                    return false;
                }

                string name = pieces[0].Trim();
                if (Array.IndexOf(names, name) < 0 || parsed.Exists(pair => pair.Key == name))
                {
                    return false;
                }

                if (!int.TryParse(
                        pieces[1].Trim(),
                        System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out int power) ||
                    power < 0 || power > 1000)
                {
                    return false;
                }

                parsed.Add(new KeyValuePair<string, int>(name, power));
            }

            effects = parsed.ToArray();
            return true;
        }

        /// <summary>写成 <c>EFFECT:power|…</c>，按给定的顺序。</summary>
        public static string ComposeCookingEffects(IEnumerable<KeyValuePair<string, int>> effects)
        {
            if (effects == null)
            {
                return string.Empty;
            }

            return string.Join("|", effects.Select(pair =>
                pair.Key + ":" + pair.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        private static KeyValuePair<string, string> Pair(string name, string label) =>
            new KeyValuePair<string, string>(name, label);
    }

    /// <summary>
    /// 食物的效果：料理效果（<see cref="AddonItemEffects.CookingEffects"/>）加上 EGG_RESIST。
    /// 写成 <c>NAME:level|…</c>，level 是 -100 到 100 的整数，即这道菜的最终效果等级。
    /// </summary>
    public static class AddonFoodEffects
    {
        /// <summary>满胃的饱腹度。</summary>
        public const int MaxFullness = 28;

        /// <summary>效果名和英文显示名：先是料理效果，最后是 EGG_RESIST。</summary>
        public static readonly KeyValuePair<string, string>[] All = AddonItemEffects.CookingEffects
            .Concat(new[] { new KeyValuePair<string, string>("EGG_RESIST", "Egg resistance") })
            .ToArray();

        /// <summary>
        /// 解析效果表。空串得到空列表；空段跳过。名字必须在 <see cref="All"/> 里且不重复，level 是 -100 到 100 的整数。
        /// 结果保持写的顺序。格式不对时返回 false，<paramref name="error"/> 是英文说明，列表为空。
        /// </summary>
        public static bool TryParse(string text, out List<KeyValuePair<string, int>> effects, out string error)
        {
            effects = new List<KeyValuePair<string, int>>();
            error = string.Empty;
            string value = (text ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                return true;
            }

            foreach (string raw in value.Split('|'))
            {
                string segment = raw.Trim();
                if (segment.Length == 0)
                {
                    continue;
                }

                string[] pieces = segment.Split(':');
                if (pieces.Length != 2)
                {
                    return Invalid("Effect '" + segment + "': write NAME:level.", out effects, out error);
                }

                string name = pieces[0].Trim();
                if (!All.Any(pair => pair.Key == name))
                {
                    return Invalid("Effect '" + name + "': unknown effect name.", out effects, out error);
                }

                if (effects.Exists(pair => pair.Key == name))
                {
                    return Invalid("Effect '" + name + "': listed more than once.", out effects, out error);
                }

                if (!int.TryParse(pieces[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int level) ||
                    level < -100 || level > 100)
                {
                    return Invalid("Effect '" + name + "': level must be -100 to 100.", out effects, out error);
                }

                effects.Add(new KeyValuePair<string, int>(name, level));
            }

            return true;
        }

        /// <summary>写成 <c>NAME:level|…</c>，按给定的顺序。</summary>
        public static string Compose(IEnumerable<KeyValuePair<string, int>> effects)
        {
            if (effects == null)
            {
                return string.Empty;
            }

            return string.Join("|", effects.Select(pair =>
                pair.Key + ":" + pair.Value.ToString(CultureInfo.InvariantCulture)));
        }

        private static bool Invalid(string reason, out List<KeyValuePair<string, int>> effects, out string error)
        {
            effects = new List<KeyValuePair<string, int>>();
            error = reason;
            return false;
        }
    }
}
