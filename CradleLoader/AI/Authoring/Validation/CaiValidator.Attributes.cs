#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace CradleLoader.AI.Authoring;

public static partial class CaiValidator
{
    /// <summary>行为属性表：key 必填，type 必须是支持的四种标量之一，default 必须与 type 对得上。</summary>
    static void ValidateAttributes(Dictionary<string, CaiBehaviorAttribute> attributes, List<CaiDiagnostic> result)
    {
        foreach (KeyValuePair<string, CaiBehaviorAttribute> pair in attributes)
        {
            if (string.IsNullOrWhiteSpace(pair.Key)) result.Add(Error("CAI0401", "Behavior attribute key is required."));
            CaiBehaviorAttribute? attribute = pair.Value;
            string type = attribute?.Type ?? string.Empty;
            if (type != "string" && type != "boolean" && type != "integer" && type != "number")
                result.Add(Error("CAI0402", $"Behavior attribute '{pair.Key}' has unsupported type '{type}'."));
            else if (attribute == null || attribute.Default == null ||
                     !ScalarMatches(type, attribute.Default))
                result.Add(Error("CAI0403", $"Behavior attribute '{pair.Key}' default does not match type '{type}'."));
        }
    }

    /// <summary>
    /// 目录端口的取值检查。枚举端口只接受字面量字符串（CAI0218）。number[] 必须是数字数组（CAI0216），
    /// PerChild 时长度等于子节点数（CAI0219），元素须为有限非负数，PerChild 时至少一项为正（CAI0220）。
    /// <c>{behavior.x}</c> 绑定只能用在 number、integer 端口，x 要在 behaviorAttributes 里声明成 number 或 integer（CAI0221）：
    /// 编译器只给数值端口解析绑定，其它端口上的绑定按错误处理。
    /// 其余端口按类型匹配（CAI0216），数值越界报 CAI0217 警告。
    /// </summary>
    static void ValidatePortValue(CaiTree tree, CaiNode node, CaiPortDescriptor port, JToken value,
        Dictionary<string, CaiBehaviorAttribute> attributes, List<CaiDiagnostic> result)
    {
        if (TryReadBinding(value, out string? bound))
        {
            if (port.EnumValues.Count > 0 || (port.Type != "number" && port.Type != "integer"))
            {
                result.Add(Error("CAI0221", $"Port '{port.Name}' ({port.Type}) cannot use a behavior binding; only number and integer ports can.", tree.Id, node.Id));
                return;
            }
            if (!attributes.TryGetValue(bound!, out CaiBehaviorAttribute? attribute) || attribute == null)
            {
                result.Add(Error("CAI0221", $"Port '{port.Name}' is bound to '{bound}', which is not declared in behaviorAttributes.", tree.Id, node.Id));
                return;
            }
            if (attribute.Type != "number" && attribute.Type != "integer")
                result.Add(Error("CAI0221", $"Port '{port.Name}' is bound to '{bound}', a {attribute.Type} attribute; it must be number or integer.", tree.Id, node.Id));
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

    /// <summary>number[] 端口：只接受字面量数组，元素为数字。</summary>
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

    /// <summary>值是不是 <c>{behavior.x}</c> 形式的绑定；是时给出 x。</summary>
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

    /// <summary>JSON 标量与 .cai 声明类型是否一致；类型名不认识时不在这里报错（由 CAI0402 负责）。</summary>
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
