using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using CradleLoader.Infra;

namespace CradleLoader.Loader.Packages
{
    /// <summary>把模组包解到缓存目录 <c>BepInEx/CradleLoader/cmod/&lt;Id&gt;/</c>，并叠上当前游戏版本的目录。</summary>
    internal static class ModPackageCache
    {
        const string StampFile = ".cmod-stamp";
        const string StampFormat = "1";

        /// <summary>
        /// 解包（或复用没变的缓存），设置 <see cref="ModPackage.RootDirectory"/>。
        /// 返回 true 表示这次重新写了缓存。包有问题时抛 <see cref="ModPackageException"/>。
        /// </summary>
        internal static bool Materialize(ModPackage package)
        {
            string target = Path.Combine(CLAPI.Paths.PackageCacheDir, package.Id);
            string current = GameVersionGuard.Current;
            string stamp = BuildStamp(package, current);
            string stampFile = Path.Combine(target, StampFile);

            if (Directory.Exists(target) && File.Exists(stampFile) && File.ReadAllText(stampFile) == stamp)
            {
                package.RootDirectory = target;
                return false;
            }

            if (Directory.Exists(target))
            {
                Directory.Delete(target, true);
            }

            Directory.CreateDirectory(target);
            if (package.IsFolder)
            {
                UnpackFolder(package.SourcePath, target, current);
            }
            else
            {
                UnpackZip(package.SourcePath, target, current);
            }

            // 全部写完才写戳记，中途失败下次会重来。
            File.WriteAllText(stampFile, stamp);
            package.RootDirectory = target;
            return true;
        }

        /// <summary>删掉 Id 不在 <paramref name="keepIds"/> 里的缓存目录；删不掉的只记警告。</summary>
        internal static void RemoveStale(ICollection<string> keepIds)
        {
            string root = CLAPI.Paths.PackageCacheDir;
            if (!Directory.Exists(root))
            {
                return;
            }

            var keep = new HashSet<string>(keepIds, StringComparer.OrdinalIgnoreCase);
            foreach (string dir in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(dir);
                if (keep.Contains(name))
                {
                    continue;
                }

                try
                {
                    Directory.Delete(dir, true);
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader] Failed to remove stale package cache \"{name}\": {ex.Message}");
                }
            }
        }

        /// <summary>戳记：格式版本、来源路径、当前游戏版本，加上源的大小和修改时间；文件夹包按递归统计的文件数、总字节数和最晚修改时间。</summary>
        static string BuildStamp(ModPackage package, string current)
        {
            var parts = new List<string> { StampFormat, package.SourcePath, current };
            if (package.IsFolder)
            {
                List<FileInfo> files = Directory.EnumerateFiles(package.SourcePath, "*", SearchOption.AllDirectories).Select(f => new FileInfo(f)).ToList();
                parts.Add(files.Count.ToString());
                parts.Add(files.Sum(f => f.Length).ToString());
                parts.Add(files.Select(f => f.LastWriteTimeUtc.Ticks).DefaultIfEmpty(0L).Max().ToString());
            }
            else
            {
                var file = new FileInfo(package.SourcePath);
                parts.Add(file.Length.ToString());
                parts.Add(file.LastWriteTimeUtc.Ticks.ToString());
            }

            return string.Join("|", parts);
        }

        static void UnpackZip(string path, string target, string current)
        {
            try
            {
                using FileStream stream = File.OpenRead(path);
                using var zip = new ZipArchive(stream, ZipArchiveMode.Read, false, Encoding.UTF8);
                var files = new List<(string Relative, ZipArchiveEntry Source)>();
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (name.EndsWith("/", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    CheckEntryName(name);
                    files.Add((name, entry));
                }

                Overlay(files, target, current, (source, dest) =>
                {
                    using Stream input = source.Open();
                    using FileStream output = File.Create(dest);
                    input.CopyTo(output);
                });
            }
            catch (InvalidDataException ex)
            {
                throw new ModPackageException("The package is not a valid zip file: " + ex.Message, ex);
            }
        }

        static void UnpackFolder(string source, string target, string current)
        {
            var files = new List<(string Relative, string Source)>();
            foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                files.Add((Path.GetRelativePath(source, file).Replace(Path.DirectorySeparatorChar, '/'), file));
            }

            // File.Copy 会带上源文件的只读属性，留着的话下次重建缓存时删不掉，也挡住版本目录的覆盖。
            Overlay(files, target, current, (src, dest) =>
            {
                File.Copy(src, dest, overwrite: true);
                File.SetAttributes(dest, File.GetAttributes(dest) & ~FileAttributes.ReadOnly);
            });
        }

        /// <summary>
        /// 按两遍写入：先写根目录的文件，再写当前游戏版本目录里的文件（去掉版本那一段，覆盖同路径的文件）；其他版本的目录跳过。
        /// <paramref name="relative"/> 用 <c>/</c> 分隔。
        /// </summary>
        static void Overlay<T>(List<(string Relative, T Source)> files, string target, string current, Action<T, string> copy)
        {
            void Put(T source, string relative)
            {
                string dest = Resolve(target, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                copy(source, dest);
            }

            foreach ((string relative, T source) in files)
            {
                if (VersionDirOf(relative) == null)
                {
                    Put(source, relative);
                }
            }

            if (current == null)
            {
                return;
            }

            foreach ((string relative, T source) in files)
            {
                if (VersionDirOf(relative) == current)
                {
                    Put(source, relative.Substring(current.Length + 1));
                }
            }
        }

        /// <summary>包内路径所在的版本目录名，如 <c>0.30i/Data/a.xml</c> → <c>0.30i</c>；不在版本目录里时为 null。</summary>
        static string VersionDirOf(string relative)
        {
            int slash = relative.IndexOf('/');
            if (slash <= 0)
            {
                return null;
            }

            string first = relative.Substring(0, slash);
            return ModManifest.GameVersionPattern.IsMatch(first) ? first : null;
        }

        /// <summary>包内路径必须是普通的相对路径，文件名还必须是 UTF-8 解出来的。</summary>
        static void CheckEntryName(string name)
        {
            if (name.IndexOf('�') >= 0)
            {
                throw new ModPackageException($"The file name \"{name}\" is not valid UTF-8. Re-pack the package with UTF-8 file names (for example with 7-Zip).");
            }

            if (name.StartsWith("/", StringComparison.Ordinal) || name.Contains(':') || name.Split('/').Contains(".."))
            {
                throw new ModPackageException("Unsafe path in package: " + name);
            }
        }

        /// <summary>缓存里的完整路径；拼出来不在缓存目录之内的抛异常（名字已经检查过，这里是双保险）。</summary>
        static string Resolve(string target, string relative)
        {
            string root = Path.GetFullPath(target);
            string full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new ModPackageException("Unsafe path in package: " + relative);
            }

            return full;
        }
    }
}
