using System;
using System.Text.RegularExpressions;

namespace CradleLoader.Magic.Authoring
{
    /// <summary>
    /// Where the naming rules are defined: class names, namespace segments, custom property names and string magic Ids.
    /// The editor, the generator and game-side registration share the same regexes; none may hand-write its own.
    /// </summary>
    public static class MagicIdentifier
    {
        private static readonly Regex CSharpIdentifier =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

        /// <summary>A string Id has at least two dot-separated segments; each segment is a valid C# identifier.</summary>
        private static readonly Regex MagicId =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)+$", RegexOptions.CultureInvariant);

        /// <summary>C# keywords. Class names, namespace segments and custom property names cannot be keywords, or the generated code does not compile.</summary>
        private static readonly string[] ReservedWords =
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
            "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
            "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
            "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
            "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
            "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
            "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw",
            "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using",
            "virtual", "void", "volatile", "while",
        };

        public static bool IsReservedWord(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            foreach (string reserved in ReservedWords)
            {
                if (string.Equals(reserved, value, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A valid C# identifier that is not a keyword. Used for class names and custom property names.</summary>
        public static bool IsValidName(string value) =>
            !string.IsNullOrEmpty(value) && CSharpIdentifier.IsMatch(value) && !IsReservedWord(value);

        /// <summary>Dotted namespace; every segment must pass <see cref="IsValidName"/>.</summary>
        public static bool IsValidNamespace(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            foreach (string segment in value.Split('.'))
            {
                if (!IsValidName(segment))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>String magic Id: a dotted name with at least two segments, e.g. <c>local.magic</c>.</summary>
        public static bool IsValidMagicId(string value) =>
            !string.IsNullOrEmpty(value) && MagicId.IsMatch(value);
    }
}
