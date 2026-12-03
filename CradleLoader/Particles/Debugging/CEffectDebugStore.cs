using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;

namespace CradleLoader.Particles.Debugging
{
    internal static class CEffectDebugStore
    {
        private const string RuntimeTextHeader = "/* CradleLoader.Particles live debug snapshot */\n";

        private static volatile CEffectDebugSnapshot _current = CEffectDebugSnapshot.Empty;

        internal static CEffectDebugSnapshot Current => _current;

        internal static string RuntimeText => _current.RuntimeText;

        internal static bool TryGetText(string virtualName, out string text)
        {
            if (_current.ByName.TryGetValue(CEffectSyntax.ToVirtualName(virtualName), out CEffectDebugDocument document))
            {
                text = document.Text;
                return true;
            }

            text = null;
            return false;
        }

        internal static CEffectDebugSnapshot Replace(IReadOnlyList<CEffectDebugWireFile> files)
        {
            if (files == null || files.Count == 0)
                throw new InvalidDataException("The debug snapshot contains no .ceffect files.");
            if (files.Count > CEffectDebugProtocol.MaxFiles)
                throw new InvalidDataException($"The debug snapshot contains {files.Count} files; the limit is {CEffectDebugProtocol.MaxFiles}.");

            int totalChars = 0;
            var documents = new List<CEffectDebugDocument>(files.Count);
            var byName = new Dictionary<string, CEffectDebugDocument>(StringComparer.Ordinal);

            foreach (CEffectDebugWireFile file in files)
            {
                string name = NormalizeAndValidateName(file.VirtualName);
                string text = CEffectSyntax.NormalizeText(file.Text);
                if (text.Length > CEffectDebugProtocol.MaxFileChars)
                    throw new InvalidDataException($"{name}.ceffect is larger than {CEffectDebugProtocol.MaxFileChars} characters.");

                totalChars += text.Length;
                if (totalChars > CEffectDebugProtocol.MaxTotalChars)
                    throw new InvalidDataException($"The .ceffect snapshot is larger than {CEffectDebugProtocol.MaxTotalChars} characters.");

                if (byName.ContainsKey(name))
                    throw new InvalidDataException($"Duplicate .ceffect virtual name: {name}");

                string displayPath = string.IsNullOrWhiteSpace(file.DisplayPath)
                    ? name + CEffectSyntax.Extension
                    : file.DisplayPath;
                var document = new CEffectDebugDocument(
                    name, displayPath, text, CEffectSyntax.Parse(text, displayPath));
                documents.Add(document);
                byName.Add(name, document);
            }

            ValidateIncludesExist(documents, byName);

            // 调试快照要求 @include 全部命中，因此这里的包含表就是已解析的包含表。
            Dictionary<string, CEffectBundleFile> bundle = documents.ToDictionary(
                document => document.VirtualName,
                document => new CEffectBundleFile(document.Text, document.Includes),
                StringComparer.Ordinal);

            CEffectSyntax.ValidateNoIncludeCycles(bundle, ".ceffect");
            CEffectSyntax.ValidateUniqueSectionKeys(documents.SelectMany(document =>
                document.Sections.Select(section => (section, document.DisplayPath))));

            if (!CEffectSyntax.HasRootFile(bundle))
                throw new InvalidDataException("The .ceffect include graph has no root file (it is probably cyclic).");

            var snapshot = new CEffectDebugSnapshot(
                new ReadOnlyCollection<CEffectDebugDocument>(
                    documents.OrderBy(document => document.VirtualName, StringComparer.Ordinal).ToList()),
                new ReadOnlyDictionary<string, CEffectDebugDocument>(byName),
                CEffectSyntax.BuildRuntimeText(RuntimeTextHeader, bundle),
                _current.Generation + 1,
                DateTime.Now);
            _current = snapshot;
            return snapshot;
        }

        internal static void Clear()
        {
            _current = CEffectDebugSnapshot.Empty;
        }

        private static void ValidateIncludesExist(
            IEnumerable<CEffectDebugDocument> documents,
            IReadOnlyDictionary<string, CEffectDebugDocument> byName)
        {
            foreach (CEffectDebugDocument document in documents)
            foreach (string include in document.Includes)
                if (!byName.ContainsKey(include))
                    throw new InvalidDataException(
                        $"{document.DisplayPath} includes missing file '{include}.ceffect'.");
        }

        private static string NormalizeAndValidateName(string value)
        {
            string name = CEffectSyntax.ToVirtualName(value);
            if (!CEffectSyntax.IsValidName(name))
                throw new InvalidDataException($"Invalid .ceffect virtual name: '{value}'. File names may only contain letters, digits, and underscores.");
            if (CEffectSyntax.IsReservedName(name))
                throw new InvalidDataException("The virtual name '__main' is reserved by the game particle loader.");
            return name;
        }
    }
}
