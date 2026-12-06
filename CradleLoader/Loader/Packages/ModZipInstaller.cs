// 被 .work/harness/loaderharness 链接编译：只能用基础库（BCL），不能引用游戏和 Unity。
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// 游戏内"从 zip 安装"：先 <see cref="Analyze"/>（只读 zip，不动 <c>Mods/</c>），玩家在确认框里同意后 <see cref="Install"/>：
    /// 每个包写成 <c>Mods/&lt;Id&gt;.cmod</c>（启用状态），同 Id 的旧包删掉。装没装最后都 <see cref="Discard"/> 删掉临时文件。
    /// 重启后由预加载器照常装好，和玩家手动把 .cmod 放进 Mods 一样。
    /// 这里不碰 Unity 和 BepInEx，路径都由调用方传进来，离线测试直接调。
    /// </summary>
    internal static class ModZipInstaller
    {
        /// <summary>zip 里最多多少项（防 zip 炸弹）。</summary>
        internal const int MaxEntries = 50000;

        /// <summary>解压后最多多少字节（防 zip 炸弹）：zip 里各项加起来，或者一个嵌套 .cmod 解出来的大小。</summary>
        internal const long MaxTotalBytes = 2L * 1024 * 1024 * 1024;

        /// <summary>
        /// 分析玩家选的 zip（或 .cmod），找出能装的包。不抛异常：打不开、没有包等都记进 <see cref="ZipAnalysis.Notes"/>。
        /// </summary>
        /// <param name="zipPath">玩家选的 .zip 或 .cmod 文件。</param>
        /// <param name="gameVersion">当前游戏版本（如 <c>0.30i</c>）；为 null 时不按游戏版本筛。</param>
        /// <param name="modsDir">Mods 目录：找同 Id 的旧包、定新文件名；不存在也可以。</param>
        /// <param name="tempDir">放临时文件的目录（如 <c>BepInEx/CradleLoader/install-tmp</c>），本次在下面建一个专用子目录。</param>
        /// <param name="loadedGuids">这次已经加载的全部 BepInEx 插件 GUID（含 CradleLoader 和模组包生成的），查缺依赖用。</param>
        /// <param name="pluginGuids">下次启动还启用的普通 BepInEx 插件 GUID（不含模组包生成的），查 Id 撞车用。</param>
        /// <param name="loadedVersions">这次已加载的插件 GUID → 版本串，查依赖的版本范围用；没有就传 null（只查有没有）。</param>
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

                // 在读 zip 之前记下长度和修改时间，安装前再比一次，确认期间没被换掉。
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
                    // 打不开：不是 zip 或者损坏了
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
                // 意外异常：整个 zip 当作打不开处理
                analysis.Notes.Add(new ZipNote(ZipNoteKind.NotAZip, fileName, ex.Message));
            }

            return analysis;
        }

        /// <summary>
        /// 按 <paramref name="analysis"/> 把各包装进 <paramref name="modsDir"/>。不抛异常：每个包单独成败，结果在返回值里。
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

            // 分析之后、确认之前 zip 可能被换掉了：装的就不是检查过的内容，整批都不装，让玩家重新选。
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

        /// <summary>删掉这次分析用的临时目录（<see cref="ZipAnalysis.WorkDir"/>）；删不掉就算了。可以重复调用。</summary>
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
                // 删不掉就算了
            }
        }

        /// <summary>分析时记下的 zip 长度和修改时间还对得上吗；文件没了或取不到也算变了。</summary>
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

        /// <summary>模组根下的清单路径（相对于根）。</summary>
        private const string ManifestPath = "About/About.xml";

        /// <summary>拷贝用的缓冲区大小。</summary>
        private const int CopyBufferSize = 81920;

        /// <summary>这些文件名（不论大小写）说明 zip 是 CradleLoader 或 BepInEx 本体。</summary>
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

        /// <summary>分析已经打开的 zip，结果写进 <paramref name="analysis"/>。遇到整个 zip 都不能装的情况（太大、不安全的路径、本体安装包）直接返回，Packages 留空。</summary>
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
                // 逐项累加并和余量比较，不会溢出
                if (entry.Length > MaxTotalBytes - declared)
                {
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.TooLarge, fileName));
                    return;
                }

                declared += entry.Length;
            }

            // 条目列表：路径统一用 /，跳过目录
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

            // 给别的游戏版本的包不装。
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

            // 同 Id 只留版本最高的。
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

            // 和 Mods 里现有的同 Id 包比较，决定动作、要替换的旧包和装成的文件名。
            // 文件名在这一批里一起分配：同批的包不能抢同一个名字（Id 只差大小写时 Windows 上就是同一个文件）。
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
                    // 候选名都被占了：装上会覆盖无关的文件，所以这个包不装。
                    string subject = package.Location.Length == 0 ? fileName : package.Location;
                    analysis.Notes.Add(new ZipNote(ZipNoteKind.InvalidPackage, subject,
                        "No free file name in the Mods folder (tried " + package.Id + ".cmod to " + package.Id + "-" + package.Version + "-99.cmod)."));
                    continue;
                }

                reserved.Add(package.TargetFileName);
            }

            winners.RemoveAll(package => package.TargetFileName == null);

            // 每个 Id 能找到的版本（找不到版本的记 null，表示有但版本未知）。按优先级从低到高放，后放的覆盖前面的：
            // 已加载和下次启动还启用的普通插件 → 已加载插件的版本 → Mods 里启用的同 Id 包（取最高）→ 这次要装的包（它会替换旧的）。
            // 禁用的包不算：它不会被加载。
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

                // 和某个启用中的普通插件 GUID 一样：BepInEx 只加载其中一个。
                package.ConflictsWithPlugin = ContainsGuid(pluginGuids, package.Id);
            }

            analysis.Packages.AddRange(winners.OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase));
            if (analysis.Packages.Count == 0 && analysis.Notes.Count == 0)
            {
                analysis.Notes.Add(new ZipNote(ZipNoteKind.NoPackage, fileName));
            }
        }

        /// <summary>
        /// 找出 zip 里的模组根：清单 <c>About/About.xml</c> 所在的目录（空串为 zip 根）。被更短的根包含的去掉，短的排前面。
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

        /// <summary>读一个模组根（zip 里的子目录，或者整个 zip）的清单。不行就记一条 InvalidPackage 并返回 null。</summary>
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
        /// 解出一个嵌套 .cmod（序号为 <paramref name="index"/>）并读它的清单。超大记 TooLarge，解不出或清单有误记 InvalidPackage，都返回 null。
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

            // 外层 zip 的条目数和大小只查了它自己声明的，嵌套包里面还要再查一次，否则靠它绕过上限。
            // 打不开的不在这里报，交给下面读清单时报 InvalidPackage。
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

        /// <summary>把清单里的字段拷进一个新的 <see cref="ZipPackage"/>（位置和来源由调用方填）。</summary>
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

        /// <summary>两个候选谁更应该留：版本高的优先；版本一样时 Location 按序数排在前面的优先。</summary>
        private static bool IsBetter(ZipPackage x, ZipPackage y)
        {
            int order = CompareVersions(x.Version, y.Version);
            return order != 0 ? order > 0 : string.CompareOrdinal(x.Location, y.Location) < 0;
        }

        /// <summary>比较两个版本号；解析不了的算最低，两个都解析不了时相等。</summary>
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

        /// <summary>新装和现有包比版本：任一解析不了算更新。</summary>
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
        /// 依次试 Id.cmod、Id-版本.cmod、Id-版本-2.cmod 到 -99，选第一个可用的：Mods 里没有同名的文件或文件夹（或者就是要替换的旧包），
        /// 并且同一批里别的包还没选它。都不可用时返回 null，调用方不装这个包（用最后一个会覆盖无关的文件）。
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

        /// <summary>名字可用：Mods 下没有这个文件或文件夹，或者它就是要替换的旧包。</summary>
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
        /// 版本是否满足依赖的范围。范围写坏或版本解析不了就当满足，和 ModPackageLoader.VersionSatisfies 一样宽松，不让预检本身出错。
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

        /// <summary>同 Id 的候选有 GUID 撞车的吗（不区分大小写）。</summary>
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

        /// <summary>zip 里的路径是不是在 <paramref name="root"/> 下面（不区分大小写）。</summary>
        private static bool IsUnder(string name, string root) => name.StartsWith(root, StringComparison.OrdinalIgnoreCase);

        private static bool IsUnderAny(string name, List<string> roots) => roots.Any(r => IsUnder(name, r));

        /// <summary>路径的最后一段（文件名）。</summary>
        private static string LastSegment(string name) => name.Substring(name.LastIndexOf('/') + 1);

        /// <summary>嵌套 .cmod 的条目数和声明的解压总量是否在上限内（和 ScanZip 的检查一样）。打不开时返回 true，由读清单那一步报错。</summary>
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

        /// <summary>把 input 拷进 output，<paramref name="total"/> 累计已拷的字节数；超过 MaxTotalBytes 时返回 false。</summary>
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

        /// <summary>删掉 tempDir 下以前留下的子目录；每个单独处理，删不掉就算了。</summary>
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
                    // 删不掉就算了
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
                // 删不掉就算了，Discard 会删整个目录
            }
        }

        /// <summary>
        /// 装一个包：先把新文件挪到 Mods 里目标旁边的 <c>.installing</c> 文件，再换掉目标，最后删掉要替换的旧包。失败时抛异常，由 Install 记下。
        /// 不先删旧包：临时文件在 WorkDir，可能和 Mods 不在同一个卷（那时挪动是复制，出错旧包还在）；目标旁边的挪动是改名，和替换在同一个目录里完成。
        /// 目标是文件时用 File.Replace；目标是文件夹时先改名成备份，新包放不进去就改回来，装好后才删备份，删不掉只记进 NotRemoved。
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
                    // 备份名以 "." 开头：删不掉留下来时，下次启动扫描 Mods 不会把它当成另一个包（ModFolder.IsPackage 跳过点开头的文件夹）。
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
                            // 放不回去时两个原因都要留下，并告诉玩家旧包现在在哪。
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
                // 成功时已经没有了；失败时删掉残留的，旧包不受影响。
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

        /// <summary>准备包的 .cmod 文件：整个文件就复制一份，嵌套 .cmod 用解出来的，子目录则重新打成 zip（都在 WorkDir 下）。</summary>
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

        /// <summary>把 zip 里以 <paramref name="root"/> 开头的文件（去掉前缀）打进新的 <paramref name="temp"/> zip。</summary>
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

    /// <summary><see cref="ModZipInstaller.Analyze"/> 的结果。</summary>
    internal sealed class ZipAnalysis
    {
        /// <summary>玩家选的文件。</summary>
        internal string ZipPath;

        /// <summary>分析时 zip 的字节数；安装前和现在的对一下，变了说明确认期间被换掉了。</summary>
        internal long ZipLength;

        /// <summary>分析时 zip 的最后修改时间（UTC），和 <see cref="ZipLength"/> 一起用来检查确认期间有没有被换掉。</summary>
        internal DateTime ZipWriteTimeUtc;

        /// <summary>这次分析专用的临时目录（嵌套 .cmod 解出来放这里，安装时的新包也先写在这里）。</summary>
        internal string WorkDir;

        /// <summary>能装的包，按 Id 排序。</summary>
        internal readonly List<ZipPackage> Packages = new List<ZipPackage>();

        /// <summary>没装的东西和原因，按发现的顺序。<see cref="Packages"/> 为空时，第一条就是整个 zip 装不了的主要原因。</summary>
        internal readonly List<ZipNote> Notes = new List<ZipNote>();
    }

    /// <summary>zip 里没装的一项及原因。</summary>
    internal sealed class ZipNote
    {
        internal ZipNote(ZipNoteKind kind, string subject, string detail = null)
        {
            Kind = kind;
            Subject = subject;
            Detail = detail;
        }

        internal ZipNoteKind Kind { get; }

        /// <summary>说的是哪一项，见 <see cref="ZipNoteKind"/> 各值的说明。</summary>
        internal string Subject { get; }

        /// <summary>补充说明，见 <see cref="ZipNoteKind"/> 各值的说明；可以为 null。</summary>
        internal string Detail { get; }
    }

    internal enum ZipNoteKind
    {
        /// <summary>打不开：不是 zip 或者损坏了。Subject 是文件名，Detail 是异常消息（英文）。</summary>
        NotAZip,

        /// <summary>没找到模组包：没有 <c>About/About.xml</c>，也没有 .cmod。Subject 是文件名。</summary>
        NoPackage,

        /// <summary>这是 CradleLoader 或 BepInEx 本体的安装包，要关掉游戏手动解压。Subject 是认出来的文件（zip 里的路径）。</summary>
        LoaderFiles,

        /// <summary>模组包以外有 dll：是 BepInEx 插件，游戏里装不了。Subject 是第一个 dll 的路径，Detail 是 dll 个数。</summary>
        PluginFiles,

        /// <summary>给别的游戏版本的包。Subject 是包的 Id，Detail 是它写的 GameVersion。</summary>
        OtherGameVersion,

        /// <summary>About.xml 有误或包读不出来。Subject 是包在 zip 里的位置，Detail 是原因（英文）。</summary>
        InvalidPackage,

        /// <summary>同一个 zip 里有两个同 Id 的包，只装版本高的。Subject 是 Id，Detail 是没装的那个在 zip 里的位置。</summary>
        DuplicateId,

        /// <summary>zip 里有绝对路径或 <c>..</c>，整个 zip 都不装。Subject 是那一项的路径。</summary>
        UnsafePath,

        /// <summary>项数太多或解压后太大（防 zip 炸弹），整个 zip 或这个嵌套 .cmod 不装。Subject 是文件名或 zip 里的位置。</summary>
        TooLarge,
    }

    /// <summary>安装是新装、更新、同版本重装还是降级。</summary>
    internal enum ZipPackageAction
    {
        New,
        Update,
        Reinstall,
        Downgrade,
    }

    /// <summary>zip 里一个能装的包。</summary>
    internal sealed class ZipPackage
    {
        internal string Id;
        internal string Name;
        internal string Version;
        internal string Author;
        internal string Description;

        /// <summary>About.xml 里的 GameVersion；没写时为 null。</summary>
        internal string GameVersion;

        internal readonly List<ModDependencyRecord> Dependencies = new List<ModDependencyRecord>();

        /// <summary>包里有代码（<c>Assemblies/</c> 下有 dll）：确认框提醒只装信任来源的。</summary>
        internal bool HasCode;

        internal ZipPackageAction Action;

        /// <summary>现有同 Id 包的版本（有几个时取最高的）；新装时为 null。</summary>
        internal string OldVersion;

        /// <summary>装的时候要删掉的现有包（完整路径，文件或文件夹）：同 Id、不是给别的游戏版本的，启用和禁用的都算。</summary>
        internal readonly List<string> Replaces = new List<string>();

        /// <summary>装成的文件名（在 Mods 下）：一般是 <c>&lt;Id&gt;.cmod</c>，被别的包占了时是 <c>&lt;Id&gt;-&lt;版本&gt;.cmod</c>。</summary>
        internal string TargetFileName;

        /// <summary>缺的依赖（About.xml 里写了，现在 Mods、已加载的插件、这个 zip 里都没有），有版本范围时写成 <c>Id (范围)</c>。</summary>
        internal readonly List<string> MissingDependencies = new List<string>();

        /// <summary>
        /// 依赖找到了，但版本不满足 About.xml 写的范围（只在版本已知时查）：第一项是 <c>Id (范围)</c>，第二项是找到的版本。
        /// 不影响能不能装，只在确认框里提醒。
        /// </summary>
        internal readonly List<(string Dependency, string Installed)> OutdatedDependencies = new List<(string Dependency, string Installed)>();

        /// <summary>Id 和某个启用中的普通 BepInEx 插件的 GUID 一样：装了也不会加载。</summary>
        internal bool ConflictsWithPlugin;

        /// <summary>包在 zip 里的位置，给玩家看：子目录（如 <c>Mods/HatMod/</c>）、嵌套 .cmod 的路径；整个文件就是这个包时为空串。</summary>
        internal string Location;

        /// <summary>包在 zip 里的子目录前缀（以 <c>/</c> 结尾，zip 根目录为空串）；包来自嵌套 .cmod 时为 null。</summary>
        internal string SourceRoot;

        /// <summary>嵌套 .cmod 解出来的临时文件（在 <see cref="ZipAnalysis.WorkDir"/> 下）；不是嵌套 .cmod 时为 null。</summary>
        internal string ExtractedFile;

        /// <summary>玩家选的文件本身就是这个包（zip 根目录有 About/About.xml）：安装时原样复制。</summary>
        internal bool WholeFile;
    }

    /// <summary><see cref="ModZipInstaller.Install"/> 的结果。</summary>
    internal sealed class ZipInstallResult
    {
        /// <summary>装好了的包。</summary>
        internal readonly List<ZipPackage> Installed = new List<ZipPackage>();

        /// <summary>没装上的包和原因（英文异常消息）。</summary>
        internal readonly List<(ZipPackage Package, string Error)> Failed = new List<(ZipPackage Package, string Error)>();

        /// <summary>新包装好了、旧包却删不掉的：完整路径和原因（英文）。</summary>
        internal readonly List<(string Path, string Error)> NotRemoved = new List<(string Path, string Error)>();
    }
}
