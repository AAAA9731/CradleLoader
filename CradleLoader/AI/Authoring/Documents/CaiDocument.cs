#nullable enable
using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CradleLoader.AI.Authoring;

public sealed class CaiDocument
{
    public const string FormatName = "cl.ai.behavior";
    public const int CurrentVersion = 1;

    [JsonProperty("format")]
    public string Format { get; set; } = FormatName;

    [JsonProperty("version")]
    public int Version { get; set; } = CurrentVersion;

    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("mainTree")]
    public string MainTree { get; set; } = "main";

    [JsonProperty("imports")]
    public List<string> Imports { get; set; } = new List<string>();

    [JsonProperty("behaviorAttributes")]
    public Dictionary<string, CaiBehaviorParameter> BehaviorParameters { get; set; } =
        new Dictionary<string, CaiBehaviorParameter>(StringComparer.Ordinal);

    [JsonProperty("trees")]
    public List<CaiTree> Trees { get; set; } = new List<CaiTree>();

    [JsonProperty("editor")]
    public CaiEditorState Editor { get; set; } = new CaiEditorState();

    [JsonProperty("extensions")]
    public Dictionary<string, JToken> Extensions { get; set; } =
        new Dictionary<string, JToken>(StringComparer.Ordinal);
}

public sealed class CaiBehaviorParameter
{
    [JsonProperty("type")]
    public string Type { get; set; } = "string";

    /// <summary>Default value of the parameter: the default of this entry in behaviorAttributes.</summary>
    [JsonProperty("default")]
    public JToken? Default { get; set; }

    [JsonProperty("description")]
    public string? Description { get; set; }
}

public sealed class CaiTree
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("root")]
    public string Root { get; set; } = string.Empty;

    [JsonProperty("nodes")]
    public List<CaiNode> Nodes { get; set; } = new List<CaiNode>();
}

public sealed class CaiNode
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("type")]
    public string Type { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string? Name { get; set; }

    [JsonProperty("description")]
    public string? Description { get; set; }

    [JsonProperty("ports")]
    public Dictionary<string, JToken> Ports { get; set; } =
        new Dictionary<string, JToken>(StringComparer.Ordinal);

    [JsonProperty("children")]
    public List<string> Children { get; set; } = new List<string>();
}

public sealed class CaiEditorState
{
    [JsonProperty("viewport")]
    public CaiViewport Viewport { get; set; } = new CaiViewport();

    [JsonProperty("nodes")]
    public Dictionary<string, CaiNodeLayout> Nodes { get; set; } =
        new Dictionary<string, CaiNodeLayout>(StringComparer.Ordinal);
}

public sealed class CaiViewport
{
    [JsonProperty("x")]
    public double X { get; set; }

    [JsonProperty("y")]
    public double Y { get; set; }

    [JsonProperty("zoom")]
    public double Zoom { get; set; } = 1d;
}

public sealed class CaiNodeLayout
{
    [JsonProperty("x")]
    public double X { get; set; }

    [JsonProperty("y")]
    public double Y { get; set; }

    [JsonProperty("collapsed")]
    public bool Collapsed { get; set; }
}
