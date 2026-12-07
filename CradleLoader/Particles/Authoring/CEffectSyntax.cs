// Link-compiled into CradleToolkit: may only use the base class library (BCL), no runtime types from the game, Unity or CradleLoader.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CradleLoader.Particles
{
    internal enum CEffectSectionKind
    {
        Particle,
        Timeline,
        AttackGhost,
    }

    /// <summary>Parse result of one section header <c>/* ___ KEY ___ */</c>.</summary>
    internal sealed class CEffectSection
    {
        internal CEffectSection(CEffectSectionKind kind, string key, int line)
        {
            Kind = kind;
            Key = key;
            Line = line;
        }

        internal CEffectSectionKind Kind { get; }
        internal string Key { get; }
        internal int Line { get; }

        /// <summary>Name of the section kind: SETTER, AGD, or Particle (single particles have no prefix). Used in error messages and the debug page.</summary>
        internal string Label => Kind switch
        {
            CEffectSectionKind.Timeline => "SETTER",
            CEffectSectionKind.AttackGhost => "AGD",
            _ => "Particle",
        };
    }

    /// <summary>Syntax outline of one .ceffect: which files it includes and which sections it defines.</summary>
    internal sealed class CEffectOutline
    {
        internal CEffectOutline(IList<string> includes, IList<CEffectSection> sections)
        {
            Includes = new ReadOnlyCollection<string>(includes);
            Sections = new ReadOnlyCollection<CEffectSection>(sections);
        }

        internal IReadOnlyList<string> Includes { get; }
        internal IReadOnlyList<CEffectSection> Sections { get; }
    }

    /// <summary>
    /// One file taking part in the runtime merge: its text, and the @include lines in it that resolve within the same batch.
    /// <see cref="ResolvedIncludes"/> are the batch keys of the included files; <see cref="ResolvedNames"/> are the names written as <c>@name</c> in the file,
    /// and those lines are removed in the merge. When only keys are given the two are the same (the batch key is the file name).
    /// </summary>
    internal readonly struct CEffectBundleFile
    {
        internal CEffectBundleFile(string text, IReadOnlyList<string> resolvedIncludes)
            : this(text, resolvedIncludes, resolvedIncludes)
        {
        }

        internal CEffectBundleFile(string text, IReadOnlyList<string> resolvedIncludes, IReadOnlyCollection<string> resolvedNames)
        {
            Text = text;
            ResolvedIncludes = resolvedIncludes;
            ResolvedNames = resolvedNames;
        }

        internal string Text { get; }
        internal IReadOnlyList<string> ResolvedIncludes { get; }
        internal IReadOnlyCollection<string> ResolvedNames { get; }
    }

    /// <summary>
    /// .ceffect text syntax and batch validation: section headers, the @include graph, and the merged runtime text.
    /// Embedded registration (<see cref="Effects.EffectFileRegistry"/>) and CradleToolkit's .ceffect editor and generator share this implementation.
    /// </summary>
    internal static class CEffectSyntax
    {
        internal const string Extension = ".ceffect";
        internal const string ReservedName = "__main";

        private const string ParticleExtension = ".particle";
        private const string TimelinePrefix = "SETTER.";
        private const string AttackGhostPrefix = "AGD.";

        private static readonly Regex SectionPattern = new Regex(
            @"^\s*/\*\s*___\s*(?<key>.*?)\s*___\s*\*/\s*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex IncludePattern = new Regex(
            @"^\s*@(?<name>[A-Za-z0-9_.-]+)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex NamePattern = new Regex(
            @"^\w+$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>Common rule for virtual file names and section keys: not blank, and only letters, digits and underscores.</summary>
        internal static bool IsValidName(string name) =>
            !string.IsNullOrWhiteSpace(name) && NamePattern.IsMatch(name);

        internal static bool IsReservedName(string name) =>
            string.Equals(name, ReservedName, StringComparison.Ordinal);

        /// <summary>Strips surrounding whitespace and the .ceffect / .particle extension to get the virtual file name.</summary>
        internal static string ToVirtualName(string value)
        {
            string name = (value ?? string.Empty).Trim();
            if (name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                return name.Substring(0, name.Length - Extension.Length);
            if (name.EndsWith(ParticleExtension, StringComparison.OrdinalIgnoreCase))
                return name.Substring(0, name.Length - ParticleExtension.Length);
            return name;
        }

        /// <summary>Normalizes line breaks to \n and makes sure the text ends with a line break.</summary>
        internal static string NormalizeText(string value)
        {
            string text = (value ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
            return text.EndsWith("\n", StringComparison.Ordinal) ? text : text + "\n";
        }

        /// <summary>Parses the sections and includes of one .ceffect; origin only appears in error messages.</summary>
        internal static CEffectOutline Parse(string text, string origin)
        {
            var includes = new List<string>();
            var sections = new List<CEffectSection>();
            int lineNumber = 0;
            foreach (string line in ReadLines(text))
            {
                lineNumber++;
                Match section = SectionPattern.Match(line);
                if (section.Success)
                {
                    sections.Add(ParseSection(section.Groups["key"].Value.Trim(), lineNumber, origin));
                    continue;
                }

                if (TryMatchInclude(line, out string include))
                    includes.Add(include);
            }

            return new CEffectOutline(includes, sections);
        }

        /// <summary>Keys of the same section kind must be unique within a batch; origin is used to name both sides of a clash.</summary>
        internal static void ValidateUniqueSectionKeys(IEnumerable<(CEffectSection Section, string Origin)> sections)
        {
            var owners = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach ((CEffectSection section, string origin) in sections)
            {
                string compound = section.Label + ":" + section.Key;
                if (owners.TryGetValue(compound, out string previous))
                    throw new InvalidDataException(
                        $"Duplicate {section.Label} key '{section.Key}' in {previous} and {origin}.");
                owners.Add(compound, origin);
            }
        }

        /// <summary>Depth-first detection of @include cycles; label goes into the error message.</summary>
        internal static void ValidateNoIncludeCycles(
            IReadOnlyDictionary<string, CEffectBundleFile> bundle,
            string label)
        {
            var visiting = new HashSet<string>(StringComparer.Ordinal);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in bundle.Keys)
                VisitIncludes(name, bundle, label, visiting, visited);
        }

        /// <summary>Whether there is a root file not included by any other file; an empty batch counts as true.</summary>
        internal static bool HasRootFile(IReadOnlyDictionary<string, CEffectBundleFile> bundle)
        {
            if (bundle.Count == 0)
                return true;

            var included = new HashSet<string>(StringComparer.Ordinal);
            foreach (CEffectBundleFile file in bundle.Values)
                foreach (string include in file.ResolvedIncludes)
                    included.Add(include);

            return bundle.Keys.Any(name => !included.Contains(name));
        }

        /// <summary>
        /// Merges the whole batch into one text for the vanilla loader: included files come first,
        /// resolved @include lines are removed, and unresolved ones are kept as is for the vanilla loader to handle.
        /// </summary>
        internal static string BuildRuntimeText(string header, IReadOnlyDictionary<string, CEffectBundleFile> bundle)
        {
            var builder = new StringBuilder(header);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in bundle.Keys.OrderBy(name => name, StringComparer.Ordinal))
                AppendBundleFile(name, bundle, visited, builder);
            return builder.ToString();
        }

        private static CEffectSection ParseSection(string raw, int line, string origin)
        {
            CEffectSectionKind kind = CEffectSectionKind.Particle;
            string key = raw;
            if (raw.StartsWith(TimelinePrefix, StringComparison.Ordinal))
            {
                kind = CEffectSectionKind.Timeline;
                key = raw.Substring(TimelinePrefix.Length);
            }
            else if (raw.StartsWith(AttackGhostPrefix, StringComparison.Ordinal))
            {
                kind = CEffectSectionKind.AttackGhost;
                key = raw.Substring(AttackGhostPrefix.Length);
            }

            if (!IsValidName(key))
                throw new InvalidDataException($"{origin}:{line}: invalid section key '{raw}'.");
            return new CEffectSection(kind, key, line);
        }

        private static void VisitIncludes(
            string name,
            IReadOnlyDictionary<string, CEffectBundleFile> bundle,
            string label,
            ISet<string> visiting,
            ISet<string> visited)
        {
            if (visited.Contains(name))
                return;
            if (!visiting.Add(name))
                throw new InvalidDataException($"Cyclic {label} include detected at '{name}'.");

            foreach (string include in bundle[name].ResolvedIncludes)
                VisitIncludes(include, bundle, label, visiting, visited);

            visiting.Remove(name);
            visited.Add(name);
        }

        private static void AppendBundleFile(
            string name,
            IReadOnlyDictionary<string, CEffectBundleFile> bundle,
            ISet<string> visited,
            StringBuilder builder)
        {
            if (!visited.Add(name))
                return;

            CEffectBundleFile file = bundle[name];
            foreach (string include in file.ResolvedIncludes)
                AppendBundleFile(include, bundle, visited, builder);

            builder.AppendLine().Append("/* source: ").Append(name).AppendLine(Extension + " */");
            foreach (string line in ReadLines(file.Text))
            {
                if (TryMatchInclude(line, out string include) && file.ResolvedNames.Contains(include))
                    continue;
                builder.AppendLine(line);
            }
        }

        private static bool TryMatchInclude(string line, out string name)
        {
            Match match = IncludePattern.Match(line);
            name = match.Success ? ToVirtualName(match.Groups["name"].Value) : null;
            return match.Success;
        }

        private static IEnumerable<string> ReadLines(string text)
        {
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                    yield return line;
            }
        }
    }
}
