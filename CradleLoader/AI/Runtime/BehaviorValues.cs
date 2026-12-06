#nullable enable
using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CradleLoader.AI;

internal static class BehaviorValues
{
    internal static bool IsSupported(object? value)
        => value == null || value is string || value is bool || value is byte || value is sbyte ||
           value is short || value is ushort || value is int || value is uint || value is long || value is ulong ||
           value is float || value is double || value is decimal || value is Enum || value is Vector2;

    internal static object? FromJson(JToken? value)
    {
        switch (value?.Type)
        {
            case null:
            case JTokenType.Null:
                return null;
            case JTokenType.String:
                return (string?)value;
            case JTokenType.Boolean:
                return (bool)value!;
            case JTokenType.Integer when ((JValue)value!).Value is long integer:
                return integer >= int.MinValue && integer <= int.MaxValue ? (object)(int)integer : integer;
            case JTokenType.Integer:
            case JTokenType.Float:
                return (double)value!;
            default:
                throw new InvalidOperationException("Behavior parameters must be scalar values.");
        }
    }

    internal static bool Matches(string type, object? value)
        => type switch
        {
            "string" => value is string,
            "boolean" => value is bool,
            "integer" => value is byte || value is sbyte || value is short || value is ushort || value is int ||
                         value is uint || value is long || value is ulong,
            "number" => value is byte || value is sbyte || value is short || value is ushort || value is int ||
                        value is uint || value is long || value is ulong || value is float || value is double || value is decimal,
            _ => false,
        };
}
