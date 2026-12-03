#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CradleLoader.AI.Authoring;

public static class CaiJson
{
    static readonly JsonSerializerOptions ReadOptions = CreateOptions(false);
    static readonly JsonSerializerOptions WriteOptions = CreateOptions(true);

    public static CaiDocument Parse(string json)
    {
        if (json == null) throw new ArgumentNullException(nameof(json));
        CaiDocument? document = JsonSerializer.Deserialize<CaiDocument>(json, ReadOptions);
        if (document == null) throw new JsonException("The .cai document is empty.");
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
        return JsonSerializer.Serialize(document, WriteOptions) + Environment.NewLine;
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

    static JsonSerializerOptions CreateOptions(bool indented)
        => new JsonSerializerOptions
        {
            AllowTrailingCommas = false,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            PropertyNameCaseInsensitive = false,
            WriteIndented = indented,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            MaxDepth = 128,
        };

    static void Normalize(CaiDocument document)
    {
        document.Imports ??= new List<string>();
        document.BehaviorAttributes ??= new Dictionary<string, CaiBehaviorAttribute>(StringComparer.Ordinal);
        document.Trees ??= new List<CaiTree>();
        document.Editor ??= new CaiEditorState();
        document.Extensions ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        document.Editor.Nodes ??= new Dictionary<string, CaiNodeLayout>(StringComparer.Ordinal);
        document.Editor.Viewport ??= new CaiViewport();
        foreach (CaiTree tree in document.Trees)
        {
            tree.Nodes ??= new List<CaiNode>();
            foreach (CaiNode node in tree.Nodes)
            {
                node.Ports ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                node.Children ??= new List<string>();
            }
        }
    }
}
