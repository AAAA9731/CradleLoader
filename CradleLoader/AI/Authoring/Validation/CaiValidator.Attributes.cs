#nullable enable
using System;
using System.Collections.Generic;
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

    /// <summary>端口取值：要么是声明类型的标量，要么是 <c>{behavior.xxx}</c> 形式的行为属性绑定。</summary>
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
