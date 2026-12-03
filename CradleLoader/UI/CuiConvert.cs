using System;
using System.Globalization;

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
                return value == null ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture);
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

                // 小数写回整数属性时四舍五入，不截断。
                if (value is float single && IsInteger(target))
                {
                    value = Math.Round(single);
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

        static bool IsInteger(Type type) => type == typeof(int) || type == typeof(long) || type == typeof(short)
            || type == typeof(byte) || type == typeof(uint) || type == typeof(ulong) || type == typeof(ushort) || type == typeof(sbyte);
    }
}
