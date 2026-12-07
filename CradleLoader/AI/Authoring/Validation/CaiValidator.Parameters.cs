#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace CradleLoader.AI.Authoring;

public static partial class CaiValidator
{
    /// <summary>Behavior parameter table: key is required, type must be one of the four supported scalars, and default must match type.</summary>
    static void ValidateParameters(Dictionary<string, CaiBehaviorParameter> parameters, List<CaiDiagnostic> result)
    {
        foreach (KeyValuePair<string, CaiBehaviorParameter> pair in parameters)
        {
            if (string.IsNullOrWhiteSpace(pair.Key)) result.Add(Error("CAI0401", "Behavior parameter key is required."));
            CaiBehaviorParameter? parameter = pair.Value;
            string type = parameter?.Type ?? string.Empty;
            if (type != "string" && type != "boolean" && type != "integer" && type != "number")
                result.Add(Error("CAI0402", $"Behavior parameter '{pair.Key}' has unsupported type '{type}'."));
            else if (parameter == null || parameter.Default == null ||
                     !ScalarMatches(type, parameter.Default))
                result.Add(Error("CAI0403", $"Behavior parameter '{pair.Key}' default does not match type '{type}'."));
        }
    }

    /// <summary>
    /// Value checks for catalog ports. Enum ports only accept literal strings (CAI0218). number[] must be an array of numbers (CAI0216),
    /// with length equal to the number of children when PerChild (CAI0219); elements must be finite and non-negative, and with PerChild at least one must be positive (CAI0220).
    /// <c>{behavior.x}</c> bindings can only be used on number and integer ports, and x must be declared as number or integer in behaviorAttributes (CAI0221):
    /// the compiler resolves bindings only for numeric ports, so bindings on other ports are errors.
    /// Other ports are matched by type (CAI0216); out-of-range numbers give a CAI0217 warning.
    /// </summary>
    static void ValidatePortValue(CaiTree tree, CaiNode node, CaiPortDescriptor port, JToken value,
        Dictionary<string, CaiBehaviorParameter> parameters, List<CaiDiagnostic> result)
    {
        if (TryReadBinding(value, out string? bound))
        {
            if (port.EnumValues.Count > 0 || (port.Type != "number" && port.Type != "integer"))
            {
                result.Add(Error("CAI0221", $"Port '{port.Name}' ({port.Type}) cannot use a behavior binding; only number and integer ports can.", tree.Id, node.Id));
                return;
            }
            if (!parameters.TryGetValue(bound!, out CaiBehaviorParameter? parameter) || parameter == null)
            {
                result.Add(Error("CAI0221", $"Port '{port.Name}' is bound to '{bound}', which is not declared in behaviorAttributes.", tree.Id, node.Id));
                return;
            }
            if (parameter.Type != "number" && parameter.Type != "integer")
                result.Add(Error("CAI0221", $"Port '{port.Name}' is bound to '{bound}', a {parameter.Type} parameter; it must be number or integer.", tree.Id, node.Id));
            return;
        }

        if (port.EnumValues.Count > 0)
        {
            string? text = value.Type == JTokenType.String ? (string?)value : null;
            if (text == null || !port.EnumValues.Contains(text))
                result.Add(Error("CAI0218", $"Port '{port.Name}' must be one of {string.Join(", ", port.EnumValues)}.", tree.Id, node.Id));
            return;
        }

        if (port.Type.EndsWith("[]", StringComparison.Ordinal))
        {
            ValidateNumberArray(tree, node, port, value, result);
            return;
        }

        if (!PortMatches(port.Type, value))
        {
            result.Add(Error("CAI0216", $"Port '{port.Name}' must be {port.Type} or a behavior binding.", tree.Id, node.Id));
            return;
        }

        if (value.Type == JTokenType.Integer || value.Type == JTokenType.Float)
        {
            double number = (double)value;
            if ((port.Minimum is double min && number < min) || (port.Maximum is double max && number > max))
                result.Add(new CaiDiagnostic("CAI0217", CaiDiagnosticSeverity.Warning,
                    $"Port '{port.Name}' value {number} is outside the allowed range.", tree.Id, node.Id));
        }
    }

    /// <summary>number[] ports: only literal arrays of numbers are accepted.</summary>
    static void ValidateNumberArray(CaiTree tree, CaiNode node, CaiPortDescriptor port, JToken value, List<CaiDiagnostic> result)
    {
        if (value is not JArray items || items.Any(x => x.Type != JTokenType.Integer && x.Type != JTokenType.Float))
        {
            result.Add(Error("CAI0216", $"Port '{port.Name}' must be an array of numbers.", tree.Id, node.Id));
            return;
        }

        if (port.PerChild && items.Count != node.Children.Count)
        {
            result.Add(Error("CAI0219", $"Port '{port.Name}' has {items.Count} entries but the node has {node.Children.Count} children.", tree.Id, node.Id));
            return;
        }

        double sum = 0;
        foreach (JToken item in items)
        {
            double number = (double)item;
            if (double.IsNaN(number) || double.IsInfinity(number) || number < 0)
            {
                result.Add(Error("CAI0220", $"Port '{port.Name}' entries must be finite numbers >= 0.", tree.Id, node.Id));
                return;
            }
            sum += number;
        }

        if (port.PerChild && items.Count > 0 && sum <= 0)
            result.Add(Error("CAI0220", $"Port '{port.Name}' has no positive entry; at least one weight must be above 0.", tree.Id, node.Id));
    }

    /// <summary>Whether the value is a binding of the form <c>{behavior.x}</c>; if so, gives x.</summary>
    static bool TryReadBinding(JToken? value, out string? name)
    {
        name = null;
        if (value?.Type != JTokenType.String) return false;
        string? text = (string?)value;
        if (text == null || !text.StartsWith("{behavior.", StringComparison.Ordinal) || !text.EndsWith("}", StringComparison.Ordinal)
            || text.Length <= "{behavior.}".Length) return false;
        name = text.Substring("{behavior.".Length, text.Length - "{behavior.".Length - 1);
        return true;
    }

    static bool PortMatches(string type, JToken? value)
    {
        if (value?.Type == JTokenType.String)
        {
            string? text = (string?)value;
            if (text != null && text.StartsWith("{behavior.", StringComparison.Ordinal) &&
                text.EndsWith("}", StringComparison.Ordinal))
                return text.Length > "{behavior.}".Length;
        }
        return ScalarMatches(type, value);
    }

    /// <summary>Whether a JSON scalar matches the declared .cai type; unknown type names are not reported here (CAI0402 handles them).</summary>
    static bool ScalarMatches(string type, JToken? value)
        => type switch
        {
            "string" => value?.Type == JTokenType.String,
            "boolean" => value?.Type == JTokenType.Boolean,
            "integer" => value?.Type == JTokenType.Integer,
            "number" => value?.Type == JTokenType.Integer || value?.Type == JTokenType.Float,
            _ => true,
        };
}
