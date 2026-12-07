#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CradleLoader.AI.Authoring;

/// <summary>Reads and writes .cai with Newtonsoft.Json (in the game, the copy shipped with the game). Unknown properties in a document are errors.</summary>
public static class CaiJson
{
    // JsonSerializer.Create does not apply JsonConvert.DefaultSettings.
    static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Error,
        NullValueHandling = NullValueHandling.Ignore,
        ObjectCreationHandling = ObjectCreationHandling.Replace,
        // Date-like strings in port values stay strings.
        DateParseHandling = DateParseHandling.None,
        MaxDepth = 128,
        CheckAdditionalContent = true,
    });

    public static CaiDocument Parse(string json)
    {
        if (json == null) throw new ArgumentNullException(nameof(json));
        CaiDocument? document;
        using (var reader = new JsonTextReader(new StringReader(json)))
        {
            document = Serializer.Deserialize<CaiDocument>(reader);
        }

        if (document == null) throw new JsonSerializationException("The .cai document is empty.");
        Normalize(document);
        return document;
    }

    public static CaiDocument Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path cannot be empty.", nameof(path));
        return Parse(File.ReadAllText(path, Encoding.UTF8));
    }

    public static string Serialize(CaiDocument document)
    {
        if (document == null) throw new ArgumentNullException(nameof(document));
        Normalize(document);
        var text = new StringWriter(CultureInfo.InvariantCulture);
        using (var writer = new JsonTextWriter(text) { Formatting = Formatting.Indented })
        {
            Serializer.Serialize(writer, document);
        }

        return text + Environment.NewLine;
    }

    public static void Save(string path, CaiDocument document)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path cannot be empty.", nameof(path));
        string fullPath = Path.GetFullPath(path);
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        string temporary = fullPath + ".tmp";
        File.WriteAllText(temporary, Serialize(document), new UTF8Encoding(false));
        if (File.Exists(fullPath))
        {
            string backup = fullPath + ".bak";
            File.Replace(temporary, fullPath, backup, true);
        }
        else
        {
            File.Move(temporary, fullPath);
        }
    }

    static void Normalize(CaiDocument document)
    {
        document.Imports ??= new List<string>();
        document.BehaviorParameters ??= new Dictionary<string, CaiBehaviorParameter>(StringComparer.Ordinal);
        document.Trees ??= new List<CaiTree>();
        document.Editor ??= new CaiEditorState();
        document.Extensions ??= new Dictionary<string, JToken>(StringComparer.Ordinal);
        document.Editor.Nodes ??= new Dictionary<string, CaiNodeLayout>(StringComparer.Ordinal);
        document.Editor.Viewport ??= new CaiViewport();
        foreach (CaiTree tree in document.Trees)
        {
            tree.Nodes ??= new List<CaiNode>();
            foreach (CaiNode node in tree.Nodes)
            {
                node.Ports ??= new Dictionary<string, JToken>(StringComparer.Ordinal);
                node.Children ??= new List<string>();
            }
        }
    }
}
