using System;
using System.Globalization;
using UnityEngine;

namespace CradleLoader.UI
{
    /// <summary>
    /// 生成代码里绑定用的类型转换：视图模型的属性是什么类型都行，按控件需要的类型读出来，写回时再换回属性自己的类型。
    /// 数字一律按 <see cref="CultureInfo.InvariantCulture"/> 转换。
    /// </summary>
    public static class CuiConvert
    {
        /// <summary>显示用的文字：null 为空串，数字按不变区域格式。</summary>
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

        /// <summary>颜色：Color32、Color 原样；字符串按 RRGGBBAA（可带 #，6 位时不透明）；null、空串或解析不了为 null（用控件默认色）。</summary>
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

        /// <summary>null 为 false；数字非 0 为 true；字符串按 <see cref="bool.TryParse"/>，解析不了为 false。</summary>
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

        /// <summary>null 或转换不了为 0。</summary>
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

        /// <summary>null 或转换不了为 0；小数四舍五入。</summary>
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

        /// <summary>把控件给的值换成属性的类型（<typeparamref name="T"/> 从 <paramref name="current"/> 推断）；换不了时返回 <paramref name="current"/>，属性保持原值。</summary>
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

                // 文字写回小数属性：Convert.ChangeType 解析时带 AllowThousands，"0,5" 会被读成 5，所以自己按不带千位分隔符的规则解析，读不了保留原值。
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

                // 小数写回整数属性时四舍五入，不截断。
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

        /// <summary>输入框的文字换成属性的类型；字符串属性原样返回，解析不了时返回 <paramref name="current"/>。</summary>
        public static T FromText<T>(T current, string text) => typeof(T) == typeof(string) ? (T)(object)(text ?? "") : To(current, text);

        // 只认十六进制：AllowHexSpecifier 不吃空白和正负号，写错的串直接当成没给颜色。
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
