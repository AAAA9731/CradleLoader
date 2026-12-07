using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEngine;

namespace CradleLoader.Save
{
    /// <summary>
    /// JSON reading and writing of save data, using the game's own Newtonsoft.Json.
    /// Includes converters for common Unity structs: default serialization follows properties like <c>normalized</c> and reports a self-referencing loop.
    /// </summary>
    internal static class SaveJson
    {
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        // JsonSerializer.Create does not apply JsonConvert.DefaultSettings, so other code changing the global settings cannot affect saves.
        static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            ContractResolver = new SaveContractResolver(),
            // Save content must not decide which types get created.
            TypeNameHandling = TypeNameHandling.None,
            // Collections are replaced whole by the saved ones; the default Auto appends to collections built by the constructor, duplicating lists with initial elements.
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            DateParseHandling = DateParseHandling.None,
            CheckAdditionalContent = true,
            Converters =
            {
                new Vector2Converter(),
                new Vector3Converter(),
                new Vector2IntConverter(),
                new Vector3IntConverter(),
                new ColorConverter(),
            },
        });

        internal static byte[] Serialize(object value, Type type)
        {
            var text = new StringWriter(CultureInfo.InvariantCulture);
            using (var writer = new JsonTextWriter(text))
            {
                Serializer.Serialize(writer, value, type);
            }

            return StrictUtf8.GetBytes(text.ToString());
        }

        /// <summary>Returns <c>null</c> when the save holds <c>null</c>; throws when it is not valid UTF-8 or JSON, or the type does not match.</summary>
        internal static object Deserialize(byte[] utf8, Type type)
        {
            using (var reader = new JsonTextReader(new StringReader(StrictUtf8.GetString(utf8))))
            {
                return Serializer.Deserialize(reader, type);
            }
        }

        /// <summary>Read-only fields and properties without a public setter are not stored, unless marked <c>[JsonProperty]</c>.</summary>
        sealed class SaveContractResolver : DefaultContractResolver
        {
            protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
            {
                JsonProperty property = base.CreateProperty(member, memberSerialization);
                if (!property.Writable && !property.HasMemberAttribute)
                {
                    property.Ignored = true;
                }

                return property;
            }
        }

        static readonly string[] XY = { "x", "y" };
        static readonly string[] XYZ = { "x", "y", "z" };
        static readonly string[] RGBA = { "r", "g", "b", "a" };

        /// <summary>Handles both <typeparamref name="T"/> and <c>T?</c>.</summary>
        abstract class StructConverter<T> : JsonConverter where T : struct
        {
            public override bool CanConvert(Type objectType) => objectType == typeof(T) || objectType == typeof(T?);

            // For null values Json.NET writes null directly without calling this.
            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) => Write(writer, (T)value);

            public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
                => reader.TokenType == JsonToken.Null && objectType == typeof(T?) ? null : (object)Read(reader);

            protected abstract void Write(JsonWriter writer, T value);

            protected abstract T Read(JsonReader reader);
        }

        sealed class Vector2Converter : StructConverter<Vector2>
        {
            protected override void Write(JsonWriter writer, Vector2 value) => WriteFloats(writer, XY, value.x, value.y);

            protected override Vector2 Read(JsonReader reader)
            {
                double[] v = ReadNumbers(reader, XY);
                return new Vector2((float)v[0], (float)v[1]);
            }
        }

        sealed class Vector3Converter : StructConverter<Vector3>
        {
            protected override void Write(JsonWriter writer, Vector3 value) => WriteFloats(writer, XYZ, value.x, value.y, value.z);

            protected override Vector3 Read(JsonReader reader)
            {
                double[] v = ReadNumbers(reader, XYZ);
                return new Vector3((float)v[0], (float)v[1], (float)v[2]);
            }
        }

        sealed class ColorConverter : StructConverter<Color>
        {
            protected override void Write(JsonWriter writer, Color value) => WriteFloats(writer, RGBA, value.r, value.g, value.b, value.a);

            protected override Color Read(JsonReader reader)
            {
                double[] v = ReadNumbers(reader, RGBA);
                return new Color((float)v[0], (float)v[1], (float)v[2], (float)v[3]);
            }
        }

        sealed class Vector2IntConverter : StructConverter<Vector2Int>
        {
            protected override void Write(JsonWriter writer, Vector2Int value) => WriteInts(writer, XY, value.x, value.y);

            protected override Vector2Int Read(JsonReader reader)
            {
                double[] v = ReadNumbers(reader, XY);
                return new Vector2Int((int)v[0], (int)v[1]);
            }
        }

        sealed class Vector3IntConverter : StructConverter<Vector3Int>
        {
            protected override void Write(JsonWriter writer, Vector3Int value) => WriteInts(writer, XYZ, value.x, value.y, value.z);

            protected override Vector3Int Read(JsonReader reader)
            {
                double[] v = ReadNumbers(reader, XYZ);
                return new Vector3Int((int)v[0], (int)v[1], (int)v[2]);
            }
        }

        /// <summary>Reads an object like <c>{"x":1,"y":2}</c>; names are case-insensitive, missing components are 0, extras are ignored. NaN and Infinity are stored as strings.</summary>
        static double[] ReadNumbers(JsonReader reader, string[] names)
        {
            if (reader.TokenType != JsonToken.StartObject)
            {
                throw new JsonSerializationException($"Expected an object with {string.Join(", ", names)}.");
            }

            var values = new double[names.Length];
            while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
            {
                string name = (string)reader.Value;
                reader.Read();
                int index = Array.FindIndex(names, n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                {
                    reader.Skip();
                    continue;
                }

                switch (reader.TokenType)
                {
                    case JsonToken.Integer:
                    case JsonToken.Float:
                        values[index] = Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture);
                        break;
                    case JsonToken.String:
                        values[index] = double.Parse((string)reader.Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                        break;
                    default:
                        throw new JsonSerializationException($"\"{name}\" must be a number.");
                }
            }

            return values;
        }

        // NaN and Infinity are written as strings (FloatFormatHandling defaults to String).
        static void WriteFloats(JsonWriter writer, string[] names, params float[] values)
        {
            writer.WriteStartObject();
            for (int i = 0; i < names.Length; i++)
            {
                writer.WritePropertyName(names[i]);
                writer.WriteValue(values[i]);
            }

            writer.WriteEndObject();
        }

        static void WriteInts(JsonWriter writer, string[] names, params int[] values)
        {
            writer.WriteStartObject();
            for (int i = 0; i < names.Length; i++)
            {
                writer.WritePropertyName(names[i]);
                writer.WriteValue(values[i]);
            }

            writer.WriteEndObject();
        }
    }
}
