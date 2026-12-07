// Linked into .work/harness/loaderharness: may only use the base class library (BCL), no game or Unity references.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// In-game "Install from zip": first <see cref="Analyze"/> (reads the zip only, does not touch <c>Mods/</c>), then after the player agrees in the confirm dialog, <see cref="Install"/>:
    /// each package is written as <c>Mods/&lt;Id&gt;.cmod</c> (enabled) and old packages with the same Id are deleted. Either way, <see cref="Discard"/> deletes the temporary files at the end.
    /// After a restart the preloader installs them as usual, the same as the player putting a .cmod into Mods by hand.
    /// Does not touch Unity or BepInEx; all paths are passed in by the caller, so offline tests call it directly.
    /// </summary>
    internal static class ModZipInstaller
    {
        /// <summary>Maximum number of entries in the zip (zip bomb guard).</summary>
        internal const int MaxEntries = 50000;

        /// <summary>Maximum bytes after extraction (zip bomb guard): the total of all zip entries, or the extracted size of one nested .cmod.</summary>
        internal const long MaxTotalBytes = 2L * 1024 * 1024 * 1024;

        /// <summary>
        /// Analyzes the zip (or .cmod) the player picked and finds installable packages. Does not throw: failure to open, no packages, etc. are recorded in <see cref="ZipAnalysis.Notes"/>.
        /// </summary>
        /// <param name="zipPath">The .zip or .cmod file the player picked.</param>
        /// <param name="gameVersion">Current game version (e.g. <c>0.30i</c>); null skips filtering by game version.</param>
        /// <param name="modsDir">Mods folder: used to find old packages with the same Id and pick new file names; may not exist.</param>
        /// <param name="tempDir">Folder for temporary files (e.g. <c>BepInEx/CradleLoader/install-tmp</c>); a dedicated subfolder is created under it for this run.</param>
        /// <param name="loadedGuids">GUIDs of all BepInEx plugins loaded this run (including CradleLoader and those generated from mod packages), for missing-dependency checks.</param>
        /// <param name="pluginGuids">GUIDs of plain BepInEx plugins still enabled at next launch (excluding those generated from mod packages), for Id collision checks.</param>
        /// <param name="loadedVersions">Plugin GUID → version string for plugins loaded this run, for dependency version range checks; pass null if unavailable (checks presence only).</param>
        internal static ZipAnalysis Analyze(string zipPath, string gameVersion, string modsDir, string tempDir,
            ICollection<string> loadedGuids, ICollection<string> pluginGuids, IReadOnlyDictionary<string, string> loadedVersions = null)
        {
            var analysis = new ZipAnalysis { ZipPath = zipPath };
            string fileName = Path.GetFileName(zipPath);
            try
            {
                analysis.WorkDir = Path.Combine(tempDir, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                RemoveOldWorkDirs(tempDir);
                Directory.CreateDirectory(analysis.WorkDir);

                // Record the length and modified time before reading the zip and compare again before installing, to confirm it was not replaced meanwhile.
                var info = new FileInfo(zipPath);
                analysis.ZipLength = info.Length;
                analysis.ZipWriteTimeUtc = info.LastWriteTimeUtc;

                ZipArchive zip;
                FileStream stream = null;
                try
                {
                    stream = File.OpenRead(zipPath);
                    zip = new ZipArchive(stream, ZipArchiveMode.Read, false, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    // Cannot open: not a zip, or corrupted
                    stream?.Dispose();
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.NotAZip, fileName, ex.Message));
                    return analysis;
                }

                using (stream)
                using (zip)
                {
                    ScanZip(analysis, zip, gameVersion, modsDir, loadedGuids, pluginGuids, loadedVersions);
                }
            }
            catch (Exception ex)
            {
                // Unexpected exception: treat the whole zip as unopenable
                analysis.Notes.Add(new ZipNote(ZipNoteKind.NotAZip, fileName, ex.Message));
            }

            return analysis;
        }

        /// <summary>
        /// Installs each package into <paramref name="modsDir"/> per <paramref name="analysis"/>. Does not throw: each package succeeds or fails on its own; results are in the return value.
        /// </summary>
        internal static ZipInstallResult Install(ZipAnalysis analysis, string modsDir)
        {
            var result = new ZipInstallResult();
            if (analysis == null)
            {
                return result;
            }

            try
            {
                Directory.CreateDirectory(modsDir);
            }
            catch (Exception ex)
            {
                foreach (ZipPackage package in analysis.Packages)
                {
                    result.Failed.Add((package, ex.Message));
                }

                return result;
            }

            // The zip may have been replaced between analysis and confirmation: then the content is not what was checked, so nothing is installed and the player picks again.
            if (!ZipUnchanged(analysis))
            {
                foreach (ZipPackage package in analysis.Packages)
                {
                    result.Failed.Add((package, "The file changed after it was checked. Install it again."));
                }

                return result;
            }

            foreach (ZipPackage package in analysis.Packages)
            {
                try
                {
                    InstallPackage(analysis, package, modsDir, result);
                }
                catch (Exception ex)
                {
                    result.Failed.Add((package, ex.Message));
                }
            }

            return result;
        }

        /// <summary>Deletes the temporary folder of this analysis (<see cref="ZipAnalysis.WorkDir"/>); failures are ignored. Safe to call more than once.</summary>
        internal static void Discard(ZipAnalysis analysis)
        {
            if (analysis == null || string.IsNullOrEmpty(analysis.WorkDir))
            {
                return;
            }

            try
            {
                if (Directory.Exists(analysis.WorkDir))
                {
                    Directory.Delete(analysis.WorkDir, true);
                }
            }
            catch (Exception)
            {
                // Ignore failure to delete
            }
        }

        /// <summary>Whether the zip length and modified time recorded at analysis still match; a missing or unreadable file counts as changed.</summary>
        private static bool ZipUnchanged(ZipAnalysis analysis)
        {
            try
            {
                var info = new FileInfo(analysis.ZipPath);
                return info.Length == analysis.ZipLength && info.LastWriteTimeUtc == analysis.ZipWriteTimeUtc;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Manifest path under the mod root (relative to the root).</summary>
        private const string ManifestPath = "About/About.xml";

        /// <summary>Buffer size for copying.</summary>
        private const int CopyBufferSize = 81920;

        /// <summary>These file names (case-insensitive) mark the zip as CradleLoader or BepInEx itself.</summary>
        private static readonly string[] LoaderFileNames =
        {
            "CradleLoader.dll",
            "CradleLoader.Preloader.dll",
            "BepInEx.Core.dll",
            "BepInEx.Preloader.Core.dll",
            "BepInEx.Unity.Mono.dll",
            "BepInEx.Unity.Mono.Preloader.dll",
            "winhttp.dll",
            "doorstop_config.ini",
            ".doorstop_version",
        };

        /// <summary>Analyzes an opened zip and writes results into <paramref name="analysis"/>. Returns early, leaving Packages empty, when the whole zip cannot be installed (too large, unsafe paths, a CradleLoader/BepInEx install package).</summary>
        private static void ScanZip(ZipAnalysis analysis, ZipArchive zip, string gameVersion, string modsDir,
            ICollection<string> loadedGuids, ICollection<string> pluginGuids, IReadOnlyDictionary<string, string> loadedVersions)
        {
            string fileName = Path.GetFileName(analysis.ZipPath);
            if (zip.Entries.Count > MaxEntries)
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.TooLarge, fileName));
                return;
            }

            long declared = 0;
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                // Accumulate per entry and compare against the remaining budget, so it cannot overflow
                if (entry.Length > MaxTotalBytes - declared)
                {
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.TooLarge, fileName));
                    return;
                }

                declared += entry.Length;
            }

            // Entry list: paths normalized to /, directories skipped
            var items = new List<(string Name, ZipArchiveEntry Entry)>();
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string name = entry.FullName.Replace('\\', '/');
                if (!name.EndsWith("/", StringComparison.Ordinal))
                {
                    items.Add((name, entry));
                }
            }

            foreach (var item in items)
            {
                if (item.Name.StartsWith("/", StringComparison.Ordinal) || item.Name.Contains(':') || item.Name.Split('/').Contains(".."))
                {
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.UnsafePath, item.Name));
                    return;
                }
            }

            List<string> roots = FindRoots(items);

            foreach (var item in items)
            {
                if (!IsUnderAny(item.Name, roots) && LoaderFileNames.Any(n => string.Equals(n, LastSegment(item.Name), StringComparison.OrdinalIgnoreCase)))
                {
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.LoaderFiles, item.Name));
                    return;
                }
            }

            List<(string Name, ZipArchiveEntry Entry)> nested = items
                .Where(x => !IsUnderAny(x.Name, roots) && x.Name.EndsWith(ModLayout.CmodSuffix, StringComparison.OrdinalIgnoreCase))
                .ToList();

            List<(string Name, ZipArchiveEntry Entry)> plugins = items
                .Where(x => !IsUnderAny(x.Name, roots) && x.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (plugins.Count > 0)
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.PluginFiles, plugins[0].Name, plugins.Count.ToString()));
            }

            var candidates = new List<ZipPackage>();
            foreach (string root in roots)
            {
                ZipPackage package = ReadRootPackage(analysis, items, root);
                if (package != null)
                {
                    candidates.Add(package);
                }
            }

            for (int i = 0; i < nested.Count; i++)
            {
                ZipPackage package = ReadNestedPackage(analysis, nested[i], i + 1);
                if (package != null)
                {
                    candidates.Add(package);
                }
            }

            // Packages for other game versions are not installed.
            var sameGame = new List<ZipPackage>();
            foreach (ZipPackage package in candidates)
            {
                if (gameVersion != null && package.GameVersion != null
                    && !string.Equals(package.GameVersion, gameVersion, StringComparison.OrdinalIgnoreCase))
                {
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.OtherGameVersion, package.Id, package.GameVersion));
                }
                else
                {
                    sameGame.Add(package);
                }
            }

            // Keep only the highest version per Id.
            var winners = new List<ZipPackage>();
            foreach (IGrouping<string, ZipPackage> group in sameGame.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase))
            {
                ZipPackage best = group.Aggregate((x, y) => IsBetter(y, x) ? y : x);
                winners.Add(best);
                foreach (ZipPackage other in group.Where(p => p != best))
                {
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.DuplicateId, other.Id, other.Location));
                }
            }

            // Compare with existing packages of the same Id in Mods to decide the action, the old packages to replace and the installed file name.
            // File names are assigned for the whole batch together: packages in one batch cannot take the same name (Ids differing only in case are the same file on Windows).
            List<ModPackageRecord> existing = ModFolder.ReadAll(modsDir);
            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ZipPackage package in winners)
            {
                List<ModPackageRecord> same = existing
                    .Where(p => string.Equals(p.Id, package.Id, StringComparison.OrdinalIgnoreCase) && !ModFolder.IsForOtherGameVersion(p, gameVersion))
                    .ToList();
                foreach (ModPackageRecord old in same)
                {
                    package.Replaces.Add(old.SourcePath);
                }

                ModPackageRecord newestOld = same.Count == 0 ? null : same.Aggregate((x, y) => CompareVersions(y.Version, x.Version) > 0 ? y : x);
                package.OldVersion = newestOld?.Version;
                package.Action = newestOld == null ? ZipPackageAction.New : ActionFor(package.Version, newestOld.Version);
                package.TargetFileName = ChooseTargetFileName(modsDir, package, reserved);
                if (package.TargetFileName == null)
                {
                    // All candidate names are taken: installing would overwrite an unrelated file, so this package is not installed.
                    string subject = package.Location.Length == 0 ? fileName : package.Location;
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.InvalidPackage, subject,
                        "No free file name in the Mods folder (tried " + package.Id + ".cmod to " + package.Id + "-" + package.Version + "-99.cmod)."));
                    continue;
                }

                reserved.Add(package.TargetFileName);
            }

            winners.RemoveAll(package => package.TargetFileName == null);

            // Versions found per Id (null when present but the version is unknown). Added from lowest to highest priority; later entries override earlier ones:
            // loaded and still-enabled plain plugins → versions of loaded plugins → enabled packages with the same Id in Mods (highest) → the packages being installed now (they replace old ones).
            // Disabled packages do not count: they are not loaded.
            var available = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in loadedGuids.Concat(pluginGuids))
            {
                if (guid != null)
                {
                    available[guid] = null;
                }
            }

            if (loadedVersions != null)
            {
                foreach (KeyValuePair<string, string> loaded in loadedVersions)
                {
                    available[loaded.Key] = loaded.Value;
                }
            }

            var modVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (ModPackageRecord p in existing)
            {
                if (!p.Enabled || p.Id == null || ModFolder.IsForOtherGameVersion(p, gameVersion))
                {
                    continue;
                }

                if (!modVersions.TryGetValue(p.Id, out string seen) || CompareVersions(p.Version, seen) > 0)
                {
                    modVersions[p.Id] = p.Version;
                }
            }

            foreach (KeyValuePair<string, string> mod in modVersions)
            {
                available[mod.Key] = mod.Value;
            }

            foreach (ZipPackage package in winners)
            {
                available[package.Id] = package.Version;
            }

            foreach (ZipPackage package in winners)
            {
                foreach (ModDependencyRecord dependency in package.Dependencies)
                {
                    string label = dependency.VersionRange == null ? dependency.Id : $"{dependency.Id} ({dependency.VersionRange})";
                    if (!available.TryGetValue(dependency.Id, out string installed))
                    {
                        package.MissingDependencies.Add(label);
                    }
                    else if (dependency.VersionRange != null && installed != null && !VersionSatisfies(installed, dependency.VersionRange))
                    {
                        package.OutdatedDependencies.Add((label, installed));
                    }
                }

                // Same as the GUID of an enabled plain plugin: BepInEx loads only one of them.
                package.ConflictsWithPlugin = ContainsGuid(pluginGuids, package.Id);
            }

            analysis.Packages.AddRange(winners.OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase));
            if (analysis.Packages.Count == 0 && analysis.Notes.Count == 0)
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.NoPackage, fileName));
            }
        }

        /// <summary>
        /// Finds the mod roots in the zip: folders containing the manifest <c>About/About.xml</c> (empty string for the zip root). Roots contained in shorter roots are dropped; shorter ones come first.
        /// </summary>
        private static List<string> FindRoots(List<(string Name, ZipArchiveEntry Entry)> items)
        {
            var found = new List<string>();
            foreach (var item in items)
            {
                if (!item.Name.EndsWith(ManifestPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string root = item.Name.Substring(0, item.Name.Length - ManifestPath.Length);
                if (root.Length == 0 || root.EndsWith("/", StringComparison.Ordinal))
                {
                    found.Add(root);
                }
            }

            var kept = new List<string>();
            foreach (string root in found.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(r => r.Length))
            {
                if (!kept.Any(k => IsUnder(root, k)))
                {
                    kept.Add(root);
                }
            }

            return kept;
        }

        /// <summary>Reads the manifest of a mod root (a subfolder of the zip, or the whole zip). On failure records an InvalidPackage note and returns null.</summary>
        private static ZipPackage ReadRootPackage(ZipAnalysis analysis, List<(string Name, ZipArchiveEntry Entry)> items, string root)
        {
            string location = root.Length == 0 ? Path.GetFileName(analysis.ZipPath) : root;
            if (items.Any(i => IsUnder(i.Name, root) && i.Name.IndexOf('\uFFFD') >= 0))
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.InvalidPackage, location,
                    "A file name is not valid UTF-8. Re-pack the package with UTF-8 file names (for example with 7-Zip)."));
                return null;
            }

            ZipArchiveEntry manifest = items.First(i => string.Equals(i.Name, root + ManifestPath, StringComparison.OrdinalIgnoreCase)).Entry;
            var record = new ModPackageRecord { SourcePath = analysis.ZipPath };
            try
            {
                using Stream stream = manifest.Open();
                ModManifest.Load(stream, record);
            }
            catch (ModPackageException ex)
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.InvalidPackage, location, ex.Message));
                return null;
            }
            catch (Exception ex)
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.InvalidPackage, location, "About/About.xml: " + ex.Message));
                return null;
            }

            ZipPackage package = PackageFrom(record);
            package.Location = root;
            package.SourceRoot = root;
            package.WholeFile = root.Length == 0;
            string assemblies = root + "Assemblies/";
            package.HasCode = items.Any(i => IsUnder(i.Name, assemblies) && i.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
            return package;
        }

        /// <summary>
        /// Extracts a nested .cmod (number <paramref name="index"/>) and reads its manifest. Too large records TooLarge; failure to extract or a bad manifest records InvalidPackage; both return null.
        /// </summary>
        private static ZipPackage ReadNestedPackage(ZipAnalysis analysis, (string Name, ZipArchiveEntry Entry) item, int index)
        {
            string extracted = Path.Combine(analysis.WorkDir, index + ".cmod");
            try
            {
                long total = 0;
                bool fits;
                using (Stream input = item.Entry.Open())
                using (FileStream output = File.Create(extracted))
                {
                    fits = CopyWithin(input, output, ref total);
                }

                if (!fits)
                {
                    TryDeleteFile(extracted);
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.TooLarge, item.Name));
                    return null;
                }
            }
            catch (Exception ex)
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.InvalidPackage, item.Name, ex.Message));
                return null;
            }

            // The outer zip's entry count and size cover only what it declares itself; nested packages are checked again, otherwise they could bypass the limits.
            // Unopenable ones are not reported here; reading the manifest below reports InvalidPackage.
            if (!NestedWithinLimits(extracted))
            {
                TryDeleteFile(extracted);
                analysis.Notes.Add(new ZipNote(ZipNoteKind.TooLarge, item.Name));
                return null;
            }

            var record = new ModPackageRecord { SourcePath = extracted };
            bool hasCode;
            try
            {
                using ModSource source = ModSource.Open(extracted, false);
                using Stream manifest = source.OpenManifest();
                if (manifest == null)
                {
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.InvalidPackage, item.Name, "About/About.xml not found."));
                    return null;
                }

                ModManifest.Load(manifest, record);
                hasCode = source.Files().Any(f => f.Path.StartsWith("Assemblies/", StringComparison.OrdinalIgnoreCase)
                    && f.Path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
            }
            catch (ModPackageException ex)
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.InvalidPackage, item.Name, ex.Message));
                return null;
            }
            catch (Exception ex)
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.InvalidPackage, item.Name, "About/About.xml: " + ex.Message));
                return null;
            }

            ZipPackage package = PackageFrom(record);
            package.Location = item.Name;
            package.ExtractedFile = extracted;
            package.HasCode = hasCode;
            return package;
        }

        /// <summary>Copies manifest fields into a new <see cref="ZipPackage"/> (location and source are filled in by the caller).</summary>
        private static ZipPackage PackageFrom(ModPackageRecord record)
        {
            var package = new ZipPackage
            {
                Id = record.Id,
                Name = record.Name,
                Version = record.Version,
                Author = record.Author,
                Description = record.Description,
                GameVersion = record.GameVersion,
            };
            package.Dependencies.AddRange(record.Dependencies);
            return package;
        }

        /// <summary>Which of two candidates to keep: higher version first; on equal versions, the one whose Location sorts first by ordinal.</summary>
        private static bool IsBetter(ZipPackage x, ZipPackage y)
        {
            int order = CompareVersions(x.Version, y.Version);
            return order != 0 ? order > 0 : string.CompareOrdinal(x.Location, y.Location) < 0;
        }

        /// <summary>Compares two version strings; unparsable counts as lowest, and two unparsable versions are equal.</summary>
        private static int CompareVersions(string x, string y)
        {
            bool xOk = TryParseVersion(x, out SemanticVersioning.Version xParsed);
            bool yOk = TryParseVersion(y, out SemanticVersioning.Version yParsed);
            if (!xOk || !yOk)
            {
                return xOk == yOk ? 0 : (xOk ? 1 : -1);
            }

            return xParsed.CompareTo(yParsed);
        }

        private static bool TryParseVersion(string text, out SemanticVersioning.Version version)
        {
            version = null;
            return text != null && SemanticVersioning.Version.TryParse(text, out version);
        }

        /// <summary>Compares the new package's version with an existing package: either being unparsable counts as newer.</summary>
        private static ZipPackageAction ActionFor(string newVersion, string oldVersion)
        {
            if (!TryParseVersion(newVersion, out SemanticVersioning.Version newParsed)
                || !TryParseVersion(oldVersion, out SemanticVersioning.Version oldParsed))
            {
                return ZipPackageAction.Update;
            }

            int order = newParsed.CompareTo(oldParsed);
            if (order > 0)
            {
                return ZipPackageAction.Update;
            }

            return order == 0 ? ZipPackageAction.Reinstall : ZipPackageAction.Downgrade;
        }

        /// <summary>
        /// Tries Id.cmod, Id-version.cmod, Id-version-2.cmod up to -99 and picks the first available: no file or folder with that name in Mods (or it is the old package being replaced),
        /// and not already taken by another package in the same batch. Returns null when none is available; the caller does not install the package (using the last one would overwrite an unrelated file).
        /// </summary>
        private static string ChooseTargetFileName(string modsDir, ZipPackage package, HashSet<string> reserved)
        {
            var names = new List<string> { package.Id + ".cmod", package.Id + "-" + package.Version + ".cmod" };
            for (int i = 2; i <= 99; i++)
            {
                names.Add(package.Id + "-" + package.Version + "-" + i + ".cmod");
            }

            foreach (string name in names)
            {
                if (!reserved.Contains(name) && IsFreeName(modsDir, name, package.Replaces))
                {
                    return name;
                }
            }

            return null;
        }

        /// <summary>A name is available: no such file or folder under Mods, or it is the old package being replaced.</summary>
        private static bool IsFreeName(string modsDir, string name, List<string> replaces)
        {
            string full = Path.GetFullPath(Path.Combine(modsDir, name));
            if (replaces.Any(r => string.Equals(Path.GetFullPath(r), full, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            return !File.Exists(full) && !Directory.Exists(full);
        }

        /// <summary>
        /// Whether a version satisfies the dependency range. A malformed range or unparsable version counts as satisfied, as lenient as ModPackageLoader.VersionSatisfies, so the precheck itself never fails.
        /// </summary>
        private static bool VersionSatisfies(string version, string range)
        {
            try
            {
                return SemanticVersioning.Range.Parse(range).IsSatisfied(SemanticVersioning.Version.Parse(version));
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>Whether candidates with the same Id have colliding GUIDs (case-insensitive).</summary>
        private static bool ContainsGuid(ICollection<string> guids, string id)
        {
            foreach (string guid in guids)
            {
                if (string.Equals(guid, id, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a zip path is under <paramref name="root"/> (case-insensitive).</summary>
        private static bool IsUnder(string name, string root) => name.StartsWith(root, StringComparison.OrdinalIgnoreCase);

        private static bool IsUnderAny(string name, List<string> roots) => roots.Any(r => IsUnder(name, r));

        /// <summary>Last segment of a path (the file name).</summary>
        private static string LastSegment(string name) => name.Substring(name.LastIndexOf('/') + 1);

        /// <summary>Whether a nested .cmod's entry count and declared extracted size are within limits (same checks as ScanZip). Returns true when it cannot be opened; reading the manifest reports the error.</summary>
        private static bool NestedWithinLimits(string path)
        {
            try
            {
                using FileStream stream = File.OpenRead(path);
                using var archive = new ZipArchive(stream, ZipArchiveMode.Read, false, Encoding.UTF8);
                if (archive.Entries.Count > MaxEntries)
                {
                    return false;
                }

                long declared = 0;
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (entry.Length > MaxTotalBytes - declared)
                    {
                        return false;
                    }

                    declared += entry.Length;
                }

                return true;
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>Copies input into output, accumulating copied bytes in <paramref name="total"/>; returns false when MaxTotalBytes is exceeded.</summary>
        private static bool CopyWithin(Stream input, Stream output, ref long total)
        {
            var buffer = new byte[CopyBufferSize];
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > MaxTotalBytes)
                {
                    return false;
                }

                output.Write(buffer, 0, read);
            }

            return true;
        }

        /// <summary>Deletes subfolders left over under tempDir; each is handled separately and failures are ignored.</summary>
        private static void RemoveOldWorkDirs(string tempDir)
        {
            string[] dirs;
            try
            {
                dirs = Directory.GetDirectories(tempDir);
            }
            catch (Exception)
            {
                return;
            }

            foreach (string dir in dirs)
            {
                try
                {
                    Directory.Delete(dir, true);
                }
                catch (Exception)
                {
                    // Ignore failure to delete
                }
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception)
            {
                // Ignore failure to delete; Discard deletes the whole folder
            }
        }

        /// <summary>
        /// Installs one package: moves the new file to a <c>.installing</c> file next to the target in Mods, replaces the target, then deletes the old packages being replaced. Throws on failure; Install records it.
        /// The old package is not deleted first: the temporary file is in WorkDir, possibly on a different volume from Mods (then the move is a copy, and on error the old package remains); the move next to the target is a rename, done in the same folder as the replacement.
        /// When the target is a file, File.Replace is used; when it is a folder, it is first renamed to a backup and renamed back if the new package cannot be placed; the backup is deleted only after installing, and a failed delete is only recorded in NotRemoved.
        /// </summary>
        private static void InstallPackage(ZipAnalysis analysis, ZipPackage package, string modsDir, ZipInstallResult result)
        {
            string temp = PrepareFile(analysis, package);
            string target = Path.Combine(modsDir, package.TargetFileName);
            string staged = target + ".installing";
            try
            {
                TryDeleteFile(staged);
                File.Move(temp, staged);
                if (File.Exists(target))
                {
                    File.Replace(staged, target, null);
                }
                else if (Directory.Exists(target))
                {
                    // The backup name starts with ".": if it cannot be deleted, the next launch's Mods scan does not treat it as another package (ModFolder.IsPackage skips folders starting with a dot).
                    string backup = Path.Combine(modsDir, "." + Path.GetFileName(target) + ".old-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    Directory.Move(target, backup);
                    try
                    {
                        File.Move(staged, target);
                    }
                    catch (Exception ex)
                    {
                        try
                        {
                            Directory.Move(backup, target);
                        }
                        catch (Exception restoreError)
                        {
                            // If it cannot be moved back, keep both reasons and tell the player where the old package is now.
                            throw new IOException($"{ex.Message} The old package could not be moved back ({restoreError.Message}); it is now at {backup}.", ex);
                        }

                        throw;
                    }

                    try
                    {
                        Directory.Delete(backup, true);
                    }
                    catch (Exception ex)
                    {
                        result.NotRemoved.Add((backup, ex.Message));
                    }
                }
                else
                {
                    File.Move(staged, target);
                }
            }
            finally
            {
                // Already gone on success; on failure delete the leftover; the old package is unaffected.
                TryDeleteFile(staged);
            }

            string targetFull = Path.GetFullPath(target);
            foreach (string path in package.Replaces)
            {
                try
                {
                    if (string.Equals(Path.GetFullPath(path), targetFull, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (Directory.Exists(path))
                    {
                        Directory.Delete(path, true);
                    }
                    else if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch (Exception ex)
                {
                    result.NotRemoved.Add((path, ex.Message));
                }
            }

            result.Installed.Add(package);
        }

        /// <summary>Prepares the package's .cmod file: a whole-file package is copied, a nested .cmod uses the extracted file, a subfolder is re-zipped (all under WorkDir).</summary>
        private static string PrepareFile(ZipAnalysis analysis, ZipPackage package)
        {
            if (package.WholeFile)
            {
                string copy = NewTempPath(analysis);
                File.Copy(analysis.ZipPath, copy);
                return copy;
            }

            if (package.ExtractedFile != null)
            {
                return package.ExtractedFile;
            }

            string temp = NewTempPath(analysis);
            RepackSubfolder(analysis.ZipPath, package.SourceRoot, temp);
            return temp;
        }

        /// <summary>Packs files in the zip starting with <paramref name="root"/> (prefix removed) into a new zip at <paramref name="temp"/>.</summary>
        private static void RepackSubfolder(string zipPath, string root, string temp)
        {
            long total = 0;
            using FileStream input = File.OpenRead(zipPath);
            using var zip = new ZipArchive(input, ZipArchiveMode.Read, false, Encoding.UTF8);
            using FileStream output = File.Create(temp);
            using var outZip = new ZipArchive(output, ZipArchiveMode.Create, false, Encoding.UTF8);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string name = entry.FullName.Replace('\\', '/');
                if (name.EndsWith("/", StringComparison.Ordinal) || !IsUnder(name, root))
                {
                    continue;
                }

                ZipArchiveEntry copy = outZip.CreateEntry(name.Substring(root.Length), CompressionLevel.Optimal);
                using Stream from = entry.Open();
                using Stream to = copy.Open();
                if (!CopyWithin(from, to, ref total))
                {
                    throw new InvalidDataException("The package is too large.");
                }
            }
        }

        private static string NewTempPath(ZipAnalysis analysis)
            => Path.Combine(analysis.WorkDir, Guid.NewGuid().ToString("N") + ".cmod");
    }

    /// <summary>Result of <see cref="ModZipInstaller.Analyze"/>.</summary>
    internal sealed class ZipAnalysis
    {
        /// <summary>The file the player picked.</summary>
        internal string ZipPath;

        /// <summary>Byte length of the zip at analysis; compared with the current one before installing, a change means it was replaced during confirmation.</summary>
        internal long ZipLength;

        /// <summary>Last modified time (UTC) of the zip at analysis; used with <see cref="ZipLength"/> to check whether it was replaced during confirmation.</summary>
        internal DateTime ZipWriteTimeUtc;

        /// <summary>Temporary folder dedicated to this analysis (nested .cmod files are extracted here, and new packages are written here first during install).</summary>
        internal string WorkDir;

        /// <summary>Installable packages, sorted by Id.</summary>
        internal readonly List<ZipPackage> Packages = new List<ZipPackage>();

        /// <summary>Things not installed and why, in discovery order. When <see cref="Packages"/> is empty, the first one is the main reason the whole zip cannot be installed.</summary>
        internal readonly List<ZipNote> Notes = new List<ZipNote>();
    }

    /// <summary>An item in the zip that is not installed, and why.</summary>
    internal sealed class ZipNote
    {
        internal ZipNote(ZipNoteKind kind, string subject, string detail = null)
        {
            Kind = kind;
            Subject = subject;
            Detail = detail;
        }

        internal ZipNoteKind Kind { get; }

        /// <summary>Which item it is about; see each <see cref="ZipNoteKind"/> value.</summary>
        internal string Subject { get; }

        /// <summary>Extra detail; see each <see cref="ZipNoteKind"/> value; may be null.</summary>
        internal string Detail { get; }
    }

    internal enum ZipNoteKind
    {
        /// <summary>Cannot open: not a zip, or corrupted. Subject is the file name, Detail the exception message (English).</summary>
        NotAZip,

        /// <summary>No mod package found: no <c>About/About.xml</c> and no .cmod. Subject is the file name.</summary>
        NoPackage,

        /// <summary>An install package of CradleLoader or BepInEx itself; close the game and extract it by hand. Subject is the recognized file (path in the zip).</summary>
        LoaderFiles,

        /// <summary>DLLs outside mod packages: BepInEx plugins, which cannot be installed in game. Subject is the path of the first DLL, Detail the DLL count.</summary>
        PluginFiles,

        /// <summary>A package for another game version. Subject is the package Id, Detail the GameVersion it declares.</summary>
        OtherGameVersion,

        /// <summary>About.xml is invalid or the package cannot be read. Subject is the package location in the zip, Detail the reason (English).</summary>
        InvalidPackage,

        /// <summary>Two packages with the same Id in one zip; only the higher version is installed. Subject is the Id, Detail the location in the zip of the one not installed.</summary>
        DuplicateId,

        /// <summary>The zip has an absolute path or <c>..</c>; nothing in it is installed. Subject is that entry's path.</summary>
        UnsafePath,

        /// <summary>Too many entries or too large after extraction (zip bomb guard); the whole zip or this nested .cmod is not installed. Subject is the file name or location in the zip.</summary>
        TooLarge,
    }

    /// <summary>Whether an install is new, an update, a same-version reinstall or a downgrade.</summary>
    internal enum ZipPackageAction
    {
        New,
        Update,
        Reinstall,
        Downgrade,
    }

    /// <summary>An installable package in the zip.</summary>
    internal sealed class ZipPackage
    {
        internal string Id;
        internal string Name;
        internal string Version;
        internal string Author;
        internal string Description;

        /// <summary>GameVersion from About.xml; null when not set.</summary>
        internal string GameVersion;

        internal readonly List<ModDependencyRecord> Dependencies = new List<ModDependencyRecord>();

        /// <summary>The package contains code (DLLs under <c>Assemblies/</c>): the confirm dialog reminds the player to install only from trusted sources.</summary>
        internal bool HasCode;

        internal ZipPackageAction Action;

        /// <summary>Version of the existing package with the same Id (the highest if several); null for a new install.</summary>
        internal string OldVersion;

        /// <summary>Existing packages deleted on install (full paths, files or folders): same Id, not for another game version, enabled or disabled.</summary>
        internal readonly List<string> Replaces = new List<string>();

        /// <summary>Installed file name (under Mods): usually <c>&lt;Id&gt;.cmod</c>, or <c>&lt;Id&gt;-&lt;version&gt;.cmod</c> when that is taken by another package.</summary>
        internal string TargetFileName;

        /// <summary>Missing dependencies (declared in About.xml but absent from Mods, loaded plugins and this zip), written as <c>Id (range)</c> when there is a version range.</summary>
        internal readonly List<string> MissingDependencies = new List<string>();

        /// <summary>
        /// Dependencies found but whose version does not satisfy the range in About.xml (checked only when the version is known): first item is <c>Id (range)</c>, second the version found.
        /// Does not affect whether it can be installed; only noted in the confirm dialog.
        /// </summary>
        internal readonly List<(string Dependency, string Installed)> OutdatedDependencies = new List<(string Dependency, string Installed)>();

        /// <summary>The Id equals the GUID of an enabled plain BepInEx plugin: it would not load even if installed.</summary>
        internal bool ConflictsWithPlugin;

        /// <summary>Package location in the zip, shown to the player: a subfolder (e.g. <c>Mods/HatMod/</c>) or the path of a nested .cmod; empty when the whole file is this package.</summary>
        internal string Location;

        /// <summary>Subfolder prefix of the package in the zip (ending with <c>/</c>, empty for the zip root); null when the package comes from a nested .cmod.</summary>
        internal string SourceRoot;

        /// <summary>Temporary file extracted from a nested .cmod (under <see cref="ZipAnalysis.WorkDir"/>); null when not from a nested .cmod.</summary>
        internal string ExtractedFile;

        /// <summary>The file the player picked is itself this package (About/About.xml at the zip root): copied as is on install.</summary>
        internal bool WholeFile;
    }

    /// <summary>Result of <see cref="ModZipInstaller.Install"/>.</summary>
    internal sealed class ZipInstallResult
    {
        /// <summary>Packages installed.</summary>
        internal readonly List<ZipPackage> Installed = new List<ZipPackage>();

        /// <summary>Packages not installed and why (English exception messages).</summary>
        internal readonly List<(ZipPackage Package, string Error)> Failed = new List<(ZipPackage Package, string Error)>();

        /// <summary>Packages whose new version installed but whose old package could not be deleted: full path and reason (English).</summary>
        internal readonly List<(string Path, string Error)> NotRemoved = new List<(string Path, string Error)>();
    }
}
