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

                // 文件名只在同一个模组（程序集）里查重；不同模组可以有同名文件，合并时按"程序集名/文件名"区分。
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
                    // 逐个登记：一个文件出错（重名、名字不合法、太大）只跳过它，不影响别的模组。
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

                // 逐文件解析、查分节 key：出错的文件记一条错误后剔除，key 撞车时留先排到的，其余照常登记。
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

                // 只有登记在同一批里的 @include 才由 CradleLoader 合并，其余原样留给原版加载器。
                // @名字 先找同一个模组里的文件，没有再找别的模组里同名的（有多个时取程序集名排在前面的）。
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

        /// <summary>登记或解析时被跳过的文件，记一条错误；不在 Unity 里运行（离线测试）时只写控制台。</summary>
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

        /// <summary>按文件名取一份已登记的文件；不同模组有同名文件时取程序集名排在前面的。</summary>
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

        /// <summary>文件在合并批次里的键：程序集名/文件名。不同模组的同名文件靠它区分。</summary>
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
