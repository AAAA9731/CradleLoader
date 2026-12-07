using System;
using System.Globalization;
using UnityEngine;

namespace CradleLoader.UI
{
    /// <summary>
    /// Type conversion for bindings in generated code: view model properties can be of any type; values are read as the type the control needs and converted back to the property's own type on write.
    /// Numbers are always converted with <see cref="CultureInfo.InvariantCulture"/>.
    /// </summary>
    public static class CuiConvert
    {
        /// <summary>Display text: null becomes an empty string; numbers use the invariant culture format.</summary>
        public static string ToText<T>(T value)
        {
            if (value == null)
            {
                return "";
            }

            return value is IFormattable formattable
                ? formattable.ToString(null, CultureInfo.InvariantCulture)
                : value.ToString();
        }

        /// <summary>Color: Color32 and Color as is; strings as RRGGBBAA (optional #, opaque with 6 digits); null, empty or unparseable gives null (the control's default color).</summary>
        public static Color32? ToColor<T>(T value)
        {
            switch (value)
            {
                case null:
                    return null;
                case Color32 color:
                    return color;
                case Color color:
                    return color;
                case string text:
                    return ParseColor(text);
                default:
                    return null;
            }
        }

        /// <summary>null is false; a nonzero number is true; strings use <see cref="bool.TryParse"/>, unparseable gives false.</summary>
        public static bool ToBool<T>(T value)
        {
            switch (value)
            {
                case null:
                    return false;
                case bool flag:
                    return flag;
                case string text:
                    return bool.TryParse(text, out bool parsed) && parsed;
                default:
                    try
                    {
                        return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
                    }
                    catch (Exception ex) when (ex is InvalidCastException or FormatException)
                    {
                        return false;
                    }
            }
        }

        /// <summary>null or unconvertible gives 0.</summary>
        public static float ToFloat<T>(T value)
        {
            try
            {
                return value == null ? 0f : Convert.ToSingle(value, CultureInfo.InvariantCulture);
            }
            catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
            {
                return 0f;
            }
        }

        /// <summary>null or unconvertible gives 0; fractions are rounded.</summary>
        public static int ToInt<T>(T value)
        {
            try
            {
                return value switch
                {
                    null => 0,
                    float single => Convert.ToInt32(Math.Round(single, MidpointRounding.AwayFromZero)),
                    double number => Convert.ToInt32(Math.Round(number, MidpointRounding.AwayFromZero)),
                    _ => Convert.ToInt32(value, CultureInfo.InvariantCulture),
                };
            }
            catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
            {
                return 0;
            }
        }

        /// <summary>Converts the control's value to the property type (<typeparamref name="T"/> inferred from <paramref name="current"/>); returns <paramref name="current"/> if it cannot convert, keeping the property's value.</summary>
        public static T To<T>(T current, object value)
        {
            if (value is T same)
            {
                return same;
            }

            Type target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            try
            {
                if (target.IsEnum)
                {
                    return (T)Enum.ToObject(target, Convert.ToInt32(value, CultureInfo.InvariantCulture));
                }

                // Text written back to a fractional property: Convert.ChangeType parses with AllowThousands, reading "0,5" as 5, so parse without thousands separators here and keep the old value if it fails.
                if (value is string text && IsFraction(target))
                {
                    if (target == typeof(decimal))
                    {
                        if (!decimal.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal exact))
                        {
                            return current;
                        }

                        value = exact;
                    }
                    else
                    {
                        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                        {
                            return current;
                        }

                        value = parsed;
                    }
                }

                // A fraction written back to an integer property is rounded, not truncated.
                if (value is float single && IsInteger(target))
                {
                    value = Math.Round(single, MidpointRounding.AwayFromZero);
                }

                return (T)Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
            }
            catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException or ArgumentException)
            {
                return current;
            }
        }

        /// <summary>Converts input field text to the property type; a string property gets the text as is; returns <paramref name="current"/> if it cannot parse.</summary>
        public static T FromText<T>(T current, string text) => typeof(T) == typeof(string) ? (T)(object)(text ?? "") : To(current, text);

        // Hex only: AllowHexSpecifier accepts no whitespace or sign, so a malformed string is treated as no color.
        static Color32? ParseColor(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            string hex = text[0] == '#' ? text.Substring(1) : text;
            if ((hex.Length != 6 && hex.Length != 8) || !uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
            {
                return null;
            }

            if (hex.Length == 6)
            {
                value = (value << 8) | 0xFFu;
            }

            return new Color32((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        }

        static bool IsFraction(Type type) => type == typeof(float) || type == typeof(double) || type == typeof(decimal);

        static bool IsInteger(Type type) => type == typeof(int) || type == typeof(long) || type == typeof(short)
            || type == typeof(byte) || type == typeof(uint) || type == typeof(ulong) || type == typeof(ushort) || type == typeof(sbyte);
    }
}
