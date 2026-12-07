using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace CradleLoader.Particles.Effects
{
    internal sealed class EffectFileRegistry
    {
        internal const int MaxFileChars = 2 * 1024 * 1024;
        internal const int MaxTotalChars = 16 * 1024 * 1024;

        private const string RuntimeTextHeader = "/* CradleLoader.Particles embedded effects */\n";

        internal static readonly EffectFileRegistry Instance = new EffectFileRegistry();

        private readonly object _gate = new object();
        private readonly List<EffectFileRecord> _pending = new List<EffectFileRecord>();
        private volatile EffectFileSnapshot _snapshot = EffectFileSnapshot.Empty;
        private bool _sealed;

        private EffectFileRegistry() { }

        internal IReadOnlyList<EffectFileRecord> Files => _snapshot.Files;
        internal string RuntimeText => _snapshot.RuntimeText;
        internal bool IsSealed => _sealed;

        internal void RegisterEmbedded(Assembly owner, string resourceName, string virtualName)
        {
            if (owner == null)
                throw new ArgumentNullException(nameof(owner));
            if (string.IsNullOrWhiteSpace(resourceName))
                throw new ArgumentException("Embedded resource name is required.", nameof(resourceName));

            lock (_gate)
            {
                if (_sealed)
                    throw new InvalidOperationException("The .ceffect registry is already sealed. Register embedded effects from the plugin Awake phase.");

                EffectFileRecord existingResource = _pending.FirstOrDefault(record =>
                    record.Owner == owner && string.Equals(record.ResourceName, resourceName, StringComparison.Ordinal));
                if (existingResource != null)
                {
                    string requested = virtualName == null ? existingResource.VirtualName : NormalizeVirtualName(virtualName);
                    if (!string.Equals(existingResource.VirtualName, requested, StringComparison.Ordinal))
                        throw new InvalidOperationException(
                            $"Embedded resource '{resourceName}' is already registered as '{existingResource.VirtualName}', not '{requested}'.");
                    return;
                }

                // File names are only checked for duplicates within one mod (assembly); different mods may have files with the same name, told apart in the merge by "assembly name/file name".
                string name = NormalizeVirtualName(virtualName ?? DeriveVirtualName(resourceName));
                if (_pending.Any(record => record.Owner == owner && string.Equals(record.VirtualName, name, StringComparison.Ordinal)))
                    throw new InvalidOperationException($"Duplicate .ceffect file name '{name}' in {owner.GetName().Name}.");

                _pending.Add(new EffectFileRecord(owner, resourceName, name, ReadEmbeddedText(owner, resourceName)));
            }
        }

        internal void ScanEmbedded(IEnumerable<Assembly> assemblies)
        {
            if (assemblies == null)
                return;

            foreach (Assembly assembly in assemblies.Where(value => value != null).Distinct())
            {
                string[] resources;
                try
                {
                    resources = assembly.GetManifestResourceNames();
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"Could not inspect embedded resources in assembly '{assembly.GetName().Name}'.", ex);
                }

                foreach (string resource in resources
                             .Where(name => name.EndsWith(CEffectSyntax.Extension, StringComparison.OrdinalIgnoreCase))
                             .OrderBy(name => name, StringComparer.Ordinal))
                {
                    // Register one by one: an error in one file (duplicate name, invalid name, too large) only skips that file and does not affect other mods.
                    try
                    {
                        RegisterEmbedded(assembly, resource, null);
                    }
                    catch (Exception ex)
                    {
                        ReportSkipped(ex, $"'{resource}' in {assembly.GetName().Name}");
                    }
                }
            }
        }

        internal EffectFileSnapshot Seal()
        {
            lock (_gate)
            {
                if (_sealed)
                    return _snapshot;

                int totalChars = _pending.Sum(record => record.Text.Length);
                if (totalChars > MaxTotalChars)
                    throw new InvalidDataException($"Embedded .ceffect resources total {totalChars} characters; the limit is {MaxTotalChars}.");

                // Parse each file and check section keys: a file with errors logs one error and is dropped; on key clashes the first one wins and the rest register as usual.
                var ordered = new List<EffectFileRecord>();
                var outlines = new Dictionary<string, CEffectOutline>(StringComparer.Ordinal);
                var sectionOwners = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (EffectFileRecord record in _pending
                             .OrderBy(record => record.Owner.FullName, StringComparer.Ordinal)
                             .ThenBy(record => record.VirtualName, StringComparer.Ordinal))
                {
                    string origin = $"'{record.ResourceName}' in {record.Owner.GetName().Name}";
                    try
                    {
                        CEffectOutline outline = CEffectSyntax.Parse(record.Text, record.ResourceName);
                        var own = new Dictionary<string, string>(StringComparer.Ordinal);
                        CEffectSyntax.ValidateUniqueSectionKeys(outline.Sections.Select(section => (section, origin)));
                        foreach (CEffectSection section in outline.Sections)
                        {
                            string compound = section.Label + ":" + section.Key;
                            if (sectionOwners.TryGetValue(compound, out string previous))
                                throw new InvalidDataException(
                                    $"Duplicate {section.Label} key '{section.Key}' in {previous} and {origin}.");
                            own[compound] = origin;
                        }

                        foreach (KeyValuePair<string, string> pair in own) sectionOwners[pair.Key] = pair.Value;
                        outlines[BundleKey(record)] = outline;
                        ordered.Add(record);
                    }
                    catch (Exception ex)
                    {
                        ReportSkipped(ex, origin);
                    }
                }

                Dictionary<string, EffectFileRecord> byName =
                    ordered.ToDictionary(BundleKey, StringComparer.Ordinal);

                // Only @include lines registered in the same batch are merged by CradleLoader; the rest are left as is for the vanilla loader.
                // @name looks for a file in the same mod first, then a file with the same name in other mods (with several, the one whose assembly name sorts first).
                Dictionary<string, CEffectBundleFile> bundle = ordered.ToDictionary(
                    BundleKey,
                    record =>
                    {
                        var keys = new List<string>();
                        var names = new List<string>();
                        foreach (string include in outlines[BundleKey(record)].Includes)
                        {
                            EffectFileRecord target =
                                ordered.FirstOrDefault(other => other.Owner == record.Owner && string.Equals(other.VirtualName, include, StringComparison.Ordinal))
                                ?? ordered.FirstOrDefault(other => string.Equals(other.VirtualName, include, StringComparison.Ordinal));
                            if (target != null && !names.Contains(include))
                            {
                                keys.Add(BundleKey(target));
                                names.Add(include);
                            }
                        }

                        return new CEffectBundleFile(record.Text, keys, names);
                    },
                    StringComparer.Ordinal);

                CEffectSyntax.ValidateNoIncludeCycles(bundle, "embedded .ceffect");
                if (!CEffectSyntax.HasRootFile(bundle))
                    throw new InvalidDataException("The embedded .ceffect include graph has no root file; check for an include cycle.");

                _snapshot = new EffectFileSnapshot(
                    new ReadOnlyCollection<EffectFileRecord>(ordered),
                    new ReadOnlyDictionary<string, EffectFileRecord>(byName),
                    CEffectSyntax.BuildRuntimeText(RuntimeTextHeader, bundle));
                _sealed = true;
                return _snapshot;
            }
        }

        /// <summary>Logs one error for a file skipped during registration or parsing; outside Unity (offline tests) it only writes to the console.</summary>
        private static void ReportSkipped(Exception ex, string origin)
        {
            string message = $"Skipped .ceffect {origin}: {ex.Message}";
            try
            {
                CradleLoader.CLAPI.Errors.Report(ex, "CradleLoader.Particles " + message);
            }
            catch
            {
                Console.Error.WriteLine("[CradleLoader.Particles] " + message);
            }
        }

        /// <summary>Gets a registered file by file name; when different mods have files with the same name, the one whose assembly name sorts first.</summary>
        internal bool TryGetText(string virtualName, out string text)
        {
            string name = CEffectSyntax.ToVirtualName(virtualName);
            EffectFileRecord record = _snapshot.Files.FirstOrDefault(file => string.Equals(file.VirtualName, name, StringComparison.Ordinal));
            if (record != null)
            {
                text = record.Text;
                return true;
            }

            text = null;
            return false;
        }

        internal void Reset()
        {
            lock (_gate)
            {
                _pending.Clear();
                _snapshot = EffectFileSnapshot.Empty;
                _sealed = false;
            }
        }

        private static string ReadEmbeddedText(Assembly owner, string resourceName)
        {
            using (Stream stream = owner.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new FileNotFoundException(
                        $"Assembly '{owner.GetName().Name}' does not contain embedded resource '{resourceName}'.",
                        resourceName);

                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    string text = CEffectSyntax.NormalizeText(reader.ReadToEnd());
                    if (text.Length > MaxFileChars)
                        throw new InvalidDataException($"{resourceName} exceeds the {MaxFileChars}-character .ceffect limit.");
                    return text;
                }
            }
        }

        /// <summary>Key of the file in the merge batch: assembly name/file name. Tells apart files with the same name from different mods.</summary>
        private static string BundleKey(EffectFileRecord record) => record.Owner.GetName().Name + "/" + record.VirtualName;

        private static string DeriveVirtualName(string resourceName)
        {
            string withoutExtension = resourceName.Substring(0, resourceName.Length - CEffectSyntax.Extension.Length);
            int separator = withoutExtension.LastIndexOf('.');
            return separator < 0 ? withoutExtension : withoutExtension.Substring(separator + 1);
        }

        private static string NormalizeVirtualName(string value)
        {
            string name = CEffectSyntax.ToVirtualName(value);
            if (!CEffectSyntax.IsValidName(name))
                throw new InvalidDataException($"Invalid .ceffect virtual name '{value}'. Use only letters, digits, and underscores.");
            if (CEffectSyntax.IsReservedName(name))
                throw new InvalidDataException("The .ceffect virtual name '__main' is reserved by the game.");
            return name;
        }
    }

    internal sealed class EffectFileSnapshot
    {
        internal static readonly EffectFileSnapshot Empty = new EffectFileSnapshot(
            Array.AsReadOnly(Array.Empty<EffectFileRecord>()),
            new ReadOnlyDictionary<string, EffectFileRecord>(new Dictionary<string, EffectFileRecord>(StringComparer.Ordinal)),
            string.Empty);

        internal EffectFileSnapshot(
            IReadOnlyList<EffectFileRecord> files,
            IReadOnlyDictionary<string, EffectFileRecord> byName,
            string runtimeText)
        {
            Files = files;
            ByName = byName;
            RuntimeText = runtimeText ?? string.Empty;
        }

        internal IReadOnlyList<EffectFileRecord> Files { get; }
        internal IReadOnlyDictionary<string, EffectFileRecord> ByName { get; }
        internal string RuntimeText { get; }
    }
}
