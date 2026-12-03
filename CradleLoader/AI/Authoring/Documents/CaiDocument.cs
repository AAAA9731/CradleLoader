#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CradleLoader.AI.Authoring;

public sealed class CaiDocument
{
    public const string FormatName = "cl.ai.behavior";
    public const int CurrentVersion = 1;

    [JsonPropertyName("format")]
    public string Format { get; set; } = FormatName;

    [JsonPropertyName("version")]
    public int Version { get; set; } = CurrentVersion;

    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("mainTree")]
    public string MainTree { get; set; } = "main";

    [JsonPropertyName("imports")]
    public List<string> Imports { get; set; } = new List<string>();

    [JsonPropertyName("behaviorAttributes")]
    public Dictionary<string, CaiBehaviorAttribute> BehaviorAttributes { get; set; } =
        new Dictionary<string, CaiBehaviorAttribute>(StringComparer.Ordinal);

    [JsonPropertyName("trees")]
    public List<CaiTree> Trees { get; set; } = new List<CaiTree>();

    [JsonPropertyName("editor")]
    public CaiEditorState Editor { get; set; } = new CaiEditorState();

    [JsonPropertyName("extensions")]
    public Dictionary<string, JsonElement> Extensions { get; set; } =
        new Dictionary<string, JsonElement>(StringComparer.Ordinal);
}

public sealed class CaiBehaviorAttribute
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "string";

    [JsonPropertyName("default")]
    public JsonElement Default { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }
}

public sealed class CaiTree
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("root")]
    public string Root { get; set; } = string.Empty;

    [JsonPropertyName("nodes")]
    public List<CaiNode> Nodes { get; set; } = new List<CaiNode>();
}

public sealed class CaiNode
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("ports")]
    public Dictionary<string, JsonElement> Ports { get; set; } =
        new Dictionary<string, JsonElement>(StringComparer.Ordinal);

    [JsonPropertyName("children")]
    public List<string> Children { get; set; } = new List<string>();
}

public sealed class CaiEditorState
{
    [JsonPropertyName("viewport")]
    public CaiViewport Viewport { get; set; } = new CaiViewport();

    [JsonPropertyName("nodes")]
    public Dictionary<string, CaiNodeLayout> Nodes { get; set; } =
        new Dictionary<string, CaiNodeLayout>(StringComparer.Ordinal);
}

public sealed class CaiViewport
{
    [JsonPropertyName("x")]
    public double X { get; set; }

    [JsonPropertyName("y")]
    public double Y { get; set; }

    [JsonPropertyName("zoom")]
    public double Zoom { get; set; } = 1d;
}

public sealed class CaiNodeLayout
{
    [JsonPropertyName("x")]
    public double X { get; set; }

    [JsonPropertyName("y")]
    public double Y { get; set; }

    [JsonPropertyName("collapsed")]
    public bool Collapsed { get; set; }
}
