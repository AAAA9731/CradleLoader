using System;
using System.Collections;
using System.Globalization;
using System.Text;

namespace CradleLoader.DevConsole
{
    /// <summary>Command-line text ↔ values: argument conversion and result display.</summary>
    internal static class ConsoleValues
    {
        private const int MaxItems = 30;

        internal static object DefaultOf(Type type) => type.IsValueType ? Activator.CreateInstance(type) : null;

        internal static object Convert(string text, Type type, string name)
        {
            try
            {
                return ConvertCore(text, type);
            }
            catch (ConsoleUsageException)
            {
                throw;
            }
            catch (Exception)
            {
                throw new ConsoleUsageException("<" + name + ">: can't read '" + text + "' as " + Describe(type) + ".");
            }
        }

        private static object ConvertCore(string text, Type type)
        {
            Type underlying = Nullable.GetUnderlyingType(type);
            if (underlying != null)
            {
                return string.Equals(text, "null", StringComparison.OrdinalIgnoreCase) ? null : ConvertCore(text, underlying);
            }

            if (type == typeof(string) || type == typeof(object))
            {
                return text;
            }

            if (!type.IsValueType && string.Equals(text, "null", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (type == typeof(bool))
            {
                switch (text.Trim().ToLowerInvariant())
                {
                    case "true": case "on": case "yes": case "1": return true;
                    case "false": case "off": case "no": case "0": return false;
                    default: throw new FormatException();
                }
            }

            if (type.IsEnum)
            {
                object parsed = Enum.Parse(type, text.Trim(), ignoreCase: true);
                if (!type.IsDefined(typeof(FlagsAttribute), false) && !Enum.IsDefined(type, parsed))
                {
                    throw new FormatException();
                }

                return parsed;
            }

            if (type == typeof(char))
            {
                return text.Length == 1 ? text[0] : throw new FormatException();
            }

            if (type == typeof(nel.NelItem))
            {
                return GameTargets.Item(text);
            }

            if (type == typeof(UnityEngine.Color) || type == typeof(UnityEngine.Color32))
            {
                if (!UnityEngine.ColorUtility.TryParseHtmlString(text.StartsWith("#", StringComparison.Ordinal) ? text : "#" + text, out UnityEngine.Color color))
                {
                    throw new FormatException();
                }

                return type == typeof(UnityEngine.Color) ? (object)color : (UnityEngine.Color32)color;
            }

            if (typeof(IConvertible).IsAssignableFrom(type))
            {
                string number = text.Trim();
                if (number.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && type != typeof(float) && type != typeof(double) && type != typeof(decimal))
                {
                    return System.Convert.ChangeType(ulong.Parse(number.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture), type, CultureInfo.InvariantCulture);
                }

                // Parse decimals manually: ChangeType allows thousands separators, so "0,5" would silently read as 5.
                if (type == typeof(float) || type == typeof(double))
                {
                    return System.Convert.ChangeType(double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture), type, CultureInfo.InvariantCulture);
                }

                if (type == typeof(decimal))
                {
                    return decimal.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);
                }

                return System.Convert.ChangeType(number, type, CultureInfo.InvariantCulture);
            }

            throw new ConsoleUsageException("Values of type " + type.Name + " can't be typed in; use a path to an existing one (get/call can return it as _).");
        }

        private static string Describe(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (type.IsEnum)
            {
                return type.Name + " (" + string.Join(", ", Enum.GetNames(type)) + ")";
            }

            if (type == typeof(nel.NelItem))
            {
                return "an item (key, Addons id or name)";
            }

            return type.Name;
        }

        /// <summary>Result display: collections list their first 30 items (<see cref="MaxItems"/>), Unity objects include their name, everything else uses ToString plus the type name.</summary>
        internal static string Format(object value)
        {
            if (value == null)
            {
                return "null";
            }

            if (value is string text)
            {
                return "\"" + text + "\"";
            }

            if (value is bool b)
            {
                return b ? "true" : "false";
            }

            if (value is IFormattable formattable && (value.GetType().IsPrimitive || value is decimal))
            {
                return formattable.ToString(null, CultureInfo.InvariantCulture);
            }

            if (value is Enum)
            {
                return value.GetType().Name + "." + value;
            }

            if (value is UnityEngine.Object unityObject)
            {
                return unityObject == null ? "null (destroyed " + value.GetType().Name + ")" : "\"" + unityObject.name + "\" (" + value.GetType().Name + ")";
            }

            if (value is IEnumerable sequence && !(value is IFormattable))
            {
                // Collections use Count directly; other sequences look at most MaxItems + 1 items, so infinite sequences also end
                var collection = value as ICollection;
                int limit = collection != null ? MaxItems : MaxItems + 1;
                var builder = new StringBuilder();
                int count = 0;
                foreach (object item in sequence)
                {
                    if (count < MaxItems)
                    {
                        builder.Append("\n  [").Append(count).Append("] ").Append(FormatShort(item));
                    }

                    count++;
                    if (count == limit)
                    {
                        break;
                    }
                }

                string size;
                if (collection != null)
                {
                    size = collection.Count + (collection.Count == 1 ? " item" : " items");
                    if (collection.Count > MaxItems)
                    {
                        builder.Append("\n  … ").Append(collection.Count - MaxItems).Append(" more");
                    }
                }
                else if (count > MaxItems)
                {
                    size = MaxItems + "+ items";
                    builder.Append("\n  … more");
                }
                else
                {
                    size = count + (count == 1 ? " item" : " items");
                }

                return TypeName(value.GetType()) + " (" + size + ")" + builder;
            }

            string shown;
            try
            {
                shown = value.ToString();
            }
            catch (Exception ex)
            {
                shown = "<ToString threw " + ex.GetType().Name + ">";
            }

            string typeName = TypeName(value.GetType());
            return shown == value.GetType().FullName || shown == value.GetType().ToString() ? "{" + typeName + "}" : shown + "  {" + typeName + "}";
        }

        private static string FormatShort(object value)
        {
            string text = value is IEnumerable && !(value is string) ? "{" + TypeName(value.GetType()) + "}" : Format(value);
            int newline = text.IndexOf('\n');
            return newline >= 0 ? text.Substring(0, newline) + " …" : text;
        }

        internal static string TypeName(Type type)
        {
            if (!type.IsGenericType)
            {
                return type.Name;
            }

            string name = type.Name;
            int tick = name.IndexOf('`');
            if (tick >= 0)
            {
                name = name.Substring(0, tick);
            }

            return name + "<" + string.Join(", ", Array.ConvertAll(type.GetGenericArguments(), TypeName)) + ">";
        }
    }
}
