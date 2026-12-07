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
    /// Kind of item: plain item; staff (added to the game's staff table and equippable); grenade (thrown; see <see cref="AddonGrenadeTypes"/>);
    /// chest (gives a random prize when opened; see <see cref="AddonChestPrizes"/>); food (eaten or drunk; see <see cref="AddonFoodEffects"/>).
    /// </summary>
    public enum AddonItemKind
    {
        /// <summary>A plain item.</summary>
        Item,
        /// <summary>A staff, added to the game's staff table and equippable.</summary>
        Staff,
        /// <summary>A grenade, thrown like the vanilla grenades.</summary>
        Grenade,
        /// <summary>A chest that gives a random prize when opened.</summary>
        Chest,
        /// <summary>Food, eaten or drunk; its effects go through the game's stomach.</summary>
        Food,
    }

    /// <summary>Which tab of the game's skill menu a skill is listed under (the first five of the game's <c>SkillManager.SKILL_CTG</c>).</summary>
    public enum AddonSkillTab
    {
        /// <summary>Attack tab; the default.</summary>
        Attack,
        /// <summary>Magic tab.</summary>
        Magic,
        /// <summary>Defense tab.</summary>
        Defense,
        /// <summary>HP tab.</summary>
        HP,
        /// <summary>MP tab.</summary>
        MP,
    }

    /// <summary>Modifier keys of a trigger combination, combined bitwise.</summary>
    [Flags]
    public enum AddonKeyModifiers
    {
        None = 0,
        Ctrl = 1,
        Shift = 2,
        Alt = 4,
    }

    /// <summary>
    /// Trigger keys of a skill: the moment all keys of the combination are held, the skill's OnTrigger fires once. Join several keys with <c>+</c>; case-sensitive; an empty string means a passive skill.
    /// <list type="bullet">
    /// <item>Game buttons: lowercase, the same names as <c>&lt;key z/&gt;</c> in the game's text (<c>z x c a s d lsh ta ba la ra</c>, directions being up, down, left, right). They follow the player's key bindings and work with gamepads.</item>
    /// <item>Keyboard keys: Input System key names, see <see cref="AddonSkillKeys.All"/>; several are allowed, such as <c>E+Q</c>.</item>
    /// </list>
    /// <c>Ctrl</c>, <c>Shift</c> and <c>Alt</c> need at least one keyboard key, and the held modifiers must match exactly. The two kinds can be mixed, such as <c>ba+Ctrl+G</c>.
    /// The editor records keys with <see cref="AddonSkillKeys.TryFromPressed"/>: if every pressed key has a game button it records game buttons, otherwise the whole set as keyboard keys.
    /// </summary>
    public static class AddonSkillKeys
    {
        /// <summary>Key names usable as keyboard keys, in canonical order.</summary>
        public static readonly string[] All = BuildAll();

        /// <summary>Game buttons, in canonical order.</summary>
        public static readonly string[] GameButtons = { "lsh", "ta", "ba", "la", "ra", "z", "x", "c", "a", "s", "d" };

        public static bool IsValidOptional(string value) =>
            string.IsNullOrWhiteSpace(value) || TryParse(value, out _, out _, out _);

        /// <summary>
        /// Splits into game buttons, modifiers and keyboard keys. Returns false with all three outputs empty for empty segments, duplicates, unknown names, or modifiers only.
        /// Case-sensitive: <c>a</c> is game button A, <c>A</c> is the keyboard A key.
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
        /// Joins in canonical form: game buttons first, then Ctrl, Shift, Alt and keyboard keys. Modifiers are omitted without keyboard keys; empty string when there is nothing.
        /// Unknown names are ignored.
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

        /// <summary>Game button this keyboard key maps to under the game's default bindings; empty string if none.</summary>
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
        /// Turns recorded keys (Input System key names, left and right modifiers both count) into the written form; used by the editor's key recording.
        /// If every pressed key has a game button (see <see cref="DefaultGameButton"/>) it records game buttons; otherwise the whole set as keyboard keys.
        /// Returns false on failure, with <paramref name="error"/> as a hint for the mod author.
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

        /// <summary>How it looks in the editor: <c>ba+z</c> → ↓ + Z, <c>Ctrl+Digit1</c> → Ctrl + 1. Malformed input is returned as is.</summary>
        public static string Display(string value) => Render(value, " + ", ButtonLabel, KeyLabel);

        /// <summary>
        /// Form used in the controls column of the game's skill menu: game buttons as <c>&lt;key z/&gt;</c> tags (the game draws icons per the player's bindings), keyboard keys as text. Malformed input is returned as is.
        /// </summary>
        public static string GameText(string value) => Render(value, "+", button => "<key " + button + "/>", KeyLabel);

        /// <summary>Name of a game button in the editor.</summary>
        public static string ButtonLabel(string button) => button switch
        {
            "lsh" => "LShift",
            "ta" => "↑",
            "ba" => "↓",
            "la" => "←",
            "ra" => "→",
            _ => button.ToUpperInvariant(),
        };

        /// <summary>Display name of a keyboard key, such as <c>Digit1</c> → 1, <c>UpArrow</c> → ↑; keys without a special form are returned as is.</summary>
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

    /// <summary>When a skill is unlocked.</summary>
    public enum AddonSkillUnlockPolicy
    {
        /// <summary>When its item is obtained.</summary>
        OwnItem,

        /// <summary>When its item is used successfully.</summary>
        ConsumeOwnerItem,

        /// <summary>Only when code calls <c>CLAddonsAPI.SetSkillObtained</c>.</summary>
        External,
    }

    public sealed class AddonFormatException : Exception
    {
        public AddonFormatException(string message) : base(message) { }

        public AddonFormatException(string message, Exception innerException)
            : base(message, innerException) { }
    }

    /// <summary>Item color: <c>#RRGGBB</c> or <c>#AARRGGBB</c>; an empty string uses the color the game gives by icon.</summary>
    public static class AddonColor
    {
        public static bool IsValidOptional(string value) =>
            string.IsNullOrWhiteSpace(value) || TryParse(value, out _);

        /// <summary>Parses to 0xAARRGGBB; opaque when only 6 digits are written.</summary>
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

    /// <summary>Size of the staff image template: a grid of 3 columns and 4 rows, one staff layer per cell (several layers of one angle each take a cell), with the default staff image centered in its cell.</summary>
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
    /// One or two non-negative numbers: the values at grade 0 and grade 4; with one number every grade is the same. Staff attributes and grenade values share this form.
    /// </summary>
    public static class AddonGradeValues
    {
        /// <summary>
        /// Parses <c>1</c> or <c>1 1.4</c>: one or two finite non-negative numbers separated by spaces. Blank gives an empty array.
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

        /// <summary>Writes as <c>1 1.4</c>: invariant culture, <c>R</c> format, one space between numbers. null and empty collections give an empty string.</summary>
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

    /// <summary>One staff attribute, matching a field of the game's <c>CaneManager.CaneItem</c>. Immutable.</summary>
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

        /// <summary>XML attribute name, such as <c>NearPower</c>.</summary>
        public string Name { get; }

        /// <summary>Field name in the game's <c>CaneManager.CaneItem</c>, such as <c>near_power</c>.</summary>
        public string GameField { get; }

        /// <summary>English display name; uses the game's name where it has one.</summary>
        public string Label { get; }

        /// <summary>Value text of the default staff, such as <c>1 1.4</c>; an empty string means 1.</summary>
        public string Default { get; }

        /// <summary>Whether it is an advanced attribute.</summary>
        public bool Advanced { get; }
    }

    /// <summary>
    /// Staff attribute table, plus parsing and formatting of values, colors and glow paths. Values are one or two non-negative numbers, for grade 0 and grade 4.
    /// </summary>
    public static class AddonStaffStats
    {
        /// <summary>The game's charge glow color (pale cyan). With this color and no GlowPath, the glow is exactly vanilla.</summary>
        public const string DefaultColor = "#BAF4FF";

        /// <summary>All attributes, in the order they are written to XML.</summary>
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

        /// <summary>Looks up by XML attribute name; returns null if unknown.</summary>
        public static AddonStaffStat Find(string name) => All.FirstOrDefault(stat => stat.Name == name);

        /// <summary>Parses value text by the rules of <see cref="AddonGradeValues.TryParse"/>; blank gives an empty array, meaning ×1.</summary>
        public static bool TryParseValue(string text, out float[] values) => AddonGradeValues.TryParse(text, out values);

        /// <summary>Writes value text; see <see cref="AddonGradeValues.Format"/>.</summary>
        public static string FormatValue(IReadOnlyList<float> values) => AddonGradeValues.Format(values);

        /// <summary>
        /// Parses <c>NearPower=1 1.4;FarPower=1 1.6</c>. Names must be known and unique; values are parsed with <see cref="TryParseValue"/>.
        /// An empty string gives an empty dictionary; entries with empty values are skipped, meaning ×1.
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

        /// <summary>Writes <c>Name=value;…</c> in the order of <see cref="All"/>; empty values and unknown names are dropped.</summary>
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
        /// Glow shape: an SVG-style path with coordinates in pixels relative to the staff head, y down. Commands <c>M m L l H h V v C c Q q Z z</c>,
        /// numbers separated by commas or spaces, starting with <c>M</c> or <c>m</c>. An empty (or blank) string is valid and means the vanilla round glow.
        /// </summary>
        public static bool TryParseGlowPath(string path, out string error) => TryFlattenGlowPath(path, out _, out error);

        /// <summary>
        /// Flattens a glow path into polygons: one array <c>x0,y0,x1,y1,…</c> per subpath, in pixels, y down.
        /// Each C becomes 12 segments and each Q 8; subpaths close automatically, and those with fewer than 3 points are dropped. An empty string gives an empty list.
        /// Returns false on a syntax error, with <paramref name="polygons"/> an empty list.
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

        /// <summary>Expands path commands into subpath points; used only by <see cref="TryFlattenGlowPath"/>.</summary>
        private sealed class GlowPathBuilder
        {
            private readonly List<float[]> polygons = new List<float[]>();
            private readonly List<float> ring = new List<float>();
            private float x;
            private float y;
            private float startX;
            private float startY;

            /// <summary>
            /// Runs one command. Several argument groups are handled in turn; from the second group on, M acts as L; relative coordinates are relative to the current point at the start of each group.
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

            /// <summary>Ends the last subpath and returns all polygons.</summary>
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

            /// <summary>Splits a cubic Bézier into 12 segments, adding each segment's end point in turn (not the start point).</summary>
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

            /// <summary>Splits a quadratic Bézier into 8 segments, adding each segment's end point in turn (not the start point).</summary>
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

            /// <summary>Closes the current subpath and moves the current point back to its start. Further drawing starts a new subpath from there.</summary>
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

            /// <summary>Drops an end point that repeats the start; drops paths with fewer than 3 points, otherwise writes into polygons.</summary>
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

        /// <summary>Number of arguments in one group after a command: 0 for Z, 1 for H and V, 6 for C, 4 for Q, 2 otherwise.</summary>
        private static int ArgumentCount(char command) => char.ToUpperInvariant(command) switch
        {
            'Z' => 0,
            'H' or 'V' => 1,
            'Q' => 4,
            'C' => 6,
            _ => 2,
        };

        /// <summary>The argument count is a whole multiple of the group size; Z takes no arguments.</summary>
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

    /// <summary>Grenade type, matching one kind of vanilla grenade. Immutable.</summary>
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

        /// <summary>Value of <c>Type</c> in XML: <c>Fire</c>, <c>Stun</c> or <c>Magic</c>.</summary>
        public string Name { get; }

        /// <summary>English name, the item name in the game.</summary>
        public string Label { get; }

        /// <summary>Default HP damage text (grade 0 and grade 4), such as <c>220 350</c>.</summary>
        public string Damage { get; }

        /// <summary>Default MP damage text, such as <c>0</c>.</summary>
        public string MpDamage { get; }

        /// <summary>Default explosion radius text in tiles, such as <c>2.9 3.3</c>.</summary>
        public string Radius { get; }
    }

    /// <summary>
    /// The three vanilla grenades: Fire is throw_bomb, Stun is throw_lightbomb, Magic is throw_magicbomb.
    /// </summary>
    public static class AddonGrenadeTypes
    {
        /// <summary>Type used when <c>Type</c> is not written.</summary>
        public const string DefaultType = "Fire";

        /// <summary>The three grenades, in the order Fire, Stun, Magic.</summary>
        public static readonly AddonGrenadeType[] All =
        {
            new AddonGrenadeType("Fire", "Grenade", "220 350", "0", "2.9 3.3"),
            new AddonGrenadeType("Stun", "Stun Grenade", "55 130", "0", "6.5 7.2"),
            new AddonGrenadeType("Magic", "Magic Grenade", "7 15", "6 17", "4.5 5.8"),
        };

        /// <summary>Looks up by <c>Type</c> (case-sensitive); returns null if unknown.</summary>
        public static AddonGrenadeType Find(string name) => All.FirstOrDefault(type => type.Name == name);
    }

    /// <summary>One prize row of a chest. Immutable.</summary>
    public sealed class AddonChestPrize
    {
        /// <summary>Creates a chest prize row.</summary>
        public AddonChestPrize(string item, int count, int grade, int weight)
        {
            Item = item;
            Count = count;
            Grade = grade;
            Weight = weight;
        }

        /// <summary>A game item key (such as <c>fruit_apple0</c>) or an Addons item id.</summary>
        public string Item { get; }

        /// <summary>Count, 1 to 99.</summary>
        public int Count { get; }

        /// <summary>Grade, 0 to 4.</summary>
        public int Grade { get; }

        /// <summary>Weight, 1 to 99: how many times this row is repeated in the prize table.</summary>
        public int Weight { get; }
    }

    /// <summary>
    /// Prize table of a chest, written as <c>item[:count[:grade[:weight]]]|…</c>, such as <c>fruit_apple0:2:0:3|mymod.berry:1:2:1</c>.
    /// Defaults: count 1, grade 0, weight 1.
    /// </summary>
    public static class AddonChestPrizes
    {
        public const string DefaultColor = "#C8A060";

        private static readonly Regex PrizeItem = new Regex("^[A-Za-z0-9_./\\-]+$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Parses a prize table. An empty string gives an empty list; empty segments are skipped, whitespace around each part is ignored, and empty parts take their defaults.
        /// Returns false on a bad format, with <paramref name="error"/> an English message and the list empty.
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

        /// <summary>Writes <c>item:count:grade:weight</c> with all four parts, joined with <c>|</c>.</summary>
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

        /// <summary>Takes fallback when omitted (empty part); returns false when written but not an integer from min to max.</summary>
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

    /// <summary>Depends only on the BCL; CradleToolkit reuses these rules through a source link.</summary>
    public static class AddonIdentifier
    {
        private static readonly Regex StableId = new Regex(
            "^[a-z][a-z0-9]*(?:[._/-][a-z0-9]+)+$",
            RegexOptions.CultureInvariant);

        /// <summary>C# keywords (cannot be used directly as a class name or namespace segment).</summary>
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
        /// C# identifier: starts with a letter (including non-ASCII Unicode letters such as Chinese) or underscore, followed by letters, digits, underscores and combining characters, and is not a keyword.
        /// Matches the compiler's rules, so namespaces VS derives from folder names (such as <c>MyMod.Gegenstände</c>) are accepted too.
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
    /// Name tables for item use effects and cooking effects, matching the fields of the game's item table (VALUE, VALUE2, VALUE3, SER_CURE, SER_APPLY, RECIPEINFO).
    /// </summary>
    public static class AddonItemEffects
    {
        /// <summary>Multiplier when GradeMultiplier is not written: at the highest grade (grade 4) values are this many times those at grade 0.</summary>
        public const float DefaultGradeMultiplier = 3f;

        /// <summary>Status names (for Cure and Apply) and English display names. The game reads status bits as 64 bits, so every status listed here can be written.</summary>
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

        /// <summary>Ingredient types (the first part of RECIPEINFO) and English display names.</summary>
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

        /// <summary>Dish effects (the effect part of RECIPEINFO) and English display names.</summary>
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

        /// <summary>English name from the table; the name itself if it is not in the table.</summary>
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

        /// <summary>Names in the table, in table order.</summary>
        public static string[] Names(KeyValuePair<string, string>[] table) =>
            table.Select(pair => pair.Key).ToArray();

        /// <summary>
        /// Parses names joined with <c>|</c>, ignoring surrounding whitespace. An empty string gives an empty array; returns false if a name is not in <paramref name="allowed"/> or repeats.
        /// The result is in the order of <paramref name="allowed"/>.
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

        /// <summary>Joins with <c>|</c> in the order of <paramref name="allowed"/>; names not in allowed are dropped.</summary>
        public static string ComposeList(IEnumerable<string> names, IReadOnlyList<string> allowed)
        {
            var chosen = names == null ? new List<string>() : new List<string>(names);
            return string.Join("|", allowed.Where(name => chosen.Contains(name)));
        }

        /// <summary>
        /// Parses <c>MAXHP:45|ATK_MAGIC:40</c>. Names come from <see cref="CookingEffects"/>; values are integers from 0 to 1000.
        /// An empty string gives an empty array; returns false on a bad format, an unknown name or a repeat. The result keeps the written order.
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

        /// <summary>Writes <c>EFFECT:power|…</c> in the given order.</summary>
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
    /// Food effects: the dish effects (<see cref="AddonItemEffects.CookingEffects"/>) plus EGG_RESIST.
    /// Written as <c>NAME:level|…</c>, where level is an integer from -100 to 100: the final effect level of the dish.
    /// </summary>
    public static class AddonFoodEffects
    {
        /// <summary>Fullness of a full stomach.</summary>
        public const int MaxFullness = 28;

        /// <summary>Effect names and English display names: the dish effects first, EGG_RESIST last.</summary>
        public static readonly KeyValuePair<string, string>[] All = AddonItemEffects.CookingEffects
            .Concat(new[] { new KeyValuePair<string, string>("EGG_RESIST", "Egg resistance") })
            .ToArray();

        /// <summary>
        /// Parses an effect table. An empty string gives an empty list; empty segments are skipped. Names must be in <see cref="All"/> and unique; level is an integer from -100 to 100.
        /// The result keeps the written order. Returns false on a bad format, with <paramref name="error"/> an English message and the list empty.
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

        /// <summary>Writes <c>NAME:level|…</c> in the given order.</summary>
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
