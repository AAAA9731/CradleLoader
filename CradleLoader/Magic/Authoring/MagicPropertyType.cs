using System;
using System.Globalization;

namespace CradleLoader.Magic.Authoring
{
    /// <summary>Types supported by custom static properties. The generator uses this to choose the C# property type and literal form.</summary>
    public enum MagicPropertyType
    {
        /// <summary>32-bit integer, C# type <c>int</c>.</summary>
        Int,
        /// <summary>Single-precision float, C# type <c>float</c>; cannot be NaN or infinity.</summary>
        Float,
        /// <summary>Boolean, C# type <c>bool</c>; text accepts only lowercase <c>true</c> and <c>false</c>.</summary>
        Bool,
        /// <summary>String, C# type <c>string</c>; an empty string is valid.</summary>
        String,
    }

    /// <summary>
    /// Conversion rules between text values and typed values of custom static properties.
    /// All use the invariant culture: the editor machine's regional settings must not affect file contents.
    /// </summary>
    public static class MagicPropertyValue
    {
        /// <summary>Zero-value text of the type, used to reset Value when the type changes.</summary>
        public static string DefaultText(MagicPropertyType type)
        {
            switch (type)
            {
                case MagicPropertyType.Int: return "0";
                case MagicPropertyType.Float: return "0";
                case MagicPropertyType.Bool: return "false";
                case MagicPropertyType.String: return string.Empty;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        /// <summary>Parses the type from its text in <c>.cmagic</c> (Int, Float, Bool, String).</summary>
        public static bool TryParseType(string text, out MagicPropertyType type)
        {
            switch (text)
            {
                case "Int": type = MagicPropertyType.Int; return true;
                case "Float": type = MagicPropertyType.Float; return true;
                case "Bool": type = MagicPropertyType.Bool; return true;
                case "String": type = MagicPropertyType.String; return true;
                default: type = MagicPropertyType.Int; return false;
            }
        }

        public static string TypeToText(MagicPropertyType type) => type.ToString();

        /// <summary>Whether the text is valid for the type. String rejects only null; an empty string is valid.</summary>
        public static bool IsValid(MagicPropertyType type, string text)
        {
            switch (type)
            {
                case MagicPropertyType.Int:
                    return TryParseInt(text, out _);
                case MagicPropertyType.Float:
                    return TryParseFloat(text, out _);
                case MagicPropertyType.Bool:
                    return TryParseBool(text, out _);
                case MagicPropertyType.String:
                    return text != null;
                default:
                    return false;
            }
        }

        public static bool TryParseInt(string text, out int value) =>
            int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

        public static bool TryParseFloat(string text, out float value) =>
            float.TryParse(
                text,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture,
                out value);

        /// <summary>Accepts only lowercase <c>true</c> and <c>false</c>.</summary>
        public static bool TryParseBool(string text, out bool value)
        {
            if (string.Equals(text, "true", StringComparison.Ordinal))
            {
                value = true;
                return true;
            }

            if (string.Equals(text, "false", StringComparison.Ordinal))
            {
                value = false;
                return true;
            }

            value = false;
            return false;
        }

        public static string FormatInt(int value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>R format, so the written text reads back as the same float.</summary>
        public static string FormatFloat(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        public static string FormatBool(bool value) => value ? "true" : "false";
    }
}
