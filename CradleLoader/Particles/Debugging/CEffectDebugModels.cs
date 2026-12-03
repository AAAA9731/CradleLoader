using System;
using System.Collections.Generic;

namespace CradleLoader.Particles.Debugging
{
    /// <summary>调试快照里的一份 .ceffect：原文加上它的语法轮廓。</summary>
    internal sealed class CEffectDebugDocument
    {
        private readonly CEffectOutline _outline;

        internal CEffectDebugDocument(string virtualName, string displayPath, string text, CEffectOutline outline)
        {
            VirtualName = virtualName;
            DisplayPath = displayPath;
            Text = text;
            _outline = outline;
        }

        internal string VirtualName { get; }
        internal string DisplayPath { get; }
        internal string Text { get; }
        internal IReadOnlyList<string> Includes => _outline.Includes;
        internal IReadOnlyList<CEffectSection> Sections => _outline.Sections;
    }

    internal sealed class CEffectDebugSnapshot
    {
        internal static readonly CEffectDebugSnapshot Empty = new CEffectDebugSnapshot(
            Array.AsReadOnly(Array.Empty<CEffectDebugDocument>()),
            new Dictionary<string, CEffectDebugDocument>(StringComparer.Ordinal),
            string.Empty, 0, DateTime.MinValue);

        internal CEffectDebugSnapshot(
            IReadOnlyList<CEffectDebugDocument> documents,
            IReadOnlyDictionary<string, CEffectDebugDocument> byName,
            string runtimeText,
            int generation,
            DateTime updatedAt)
        {
            Documents = documents;
            ByName = byName;
            RuntimeText = runtimeText ?? string.Empty;
            Generation = generation;
            UpdatedAt = updatedAt;
        }

        internal IReadOnlyList<CEffectDebugDocument> Documents { get; }
        internal IReadOnlyDictionary<string, CEffectDebugDocument> ByName { get; }
        internal string RuntimeText { get; }
        internal int Generation { get; }
        internal DateTime UpdatedAt { get; }
    }
}
