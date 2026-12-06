using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// 一个模组包的内容：<c>.cmod</c>（zip）或同结构的文件夹。按包内相对路径（<c>/</c> 分隔）逐个列出文件，
    /// 不在乎是哪种形式；包内路径在列出时就检查过，不会指到包外。用完要 Dispose（zip 要关文件）。
    /// </summary>
    internal sealed class ModSource : IDisposable
    {
        const string ManifestPath = "About/About.xml";

        readonly string path;
        readonly bool isFolder;
        FileStream stream;
        ZipArchive zip;

        ModSource(string path, bool isFolder)
        {
            this.path = path;
            this.isFolder = isFolder;
        }

        /// <summary>打开包；不是合法 zip 时抛 <see cref="ModPackageException"/>。</summary>
        internal static ModSource Open(string path, bool isFolder)
        {
            var source = new ModSource(path, isFolder);
            if (!isFolder)
            {
                try
                {
                    source.stream = File.OpenRead(path);
                    source.zip = new ZipArchive(source.stream, ZipArchiveMode.Read, false, Encoding.UTF8);
                }
                catch (InvalidDataException ex)
                {
                    source.Dispose();
                    throw new ModPackageException("The package is not a valid zip file: " + ex.Message, ex);
                }
                catch
                {
                    source.Dispose();
                    throw;
                }
            }

            return source;
        }

        /// <summary>打开 <c>About/About.xml</c>（不区分大小写）；没有时返回 null。</summary>
        internal Stream OpenManifest()
        {
            if (isFolder)
            {
                string file = Path.Combine(path, "About", "About.xml");
                return File.Exists(file) ? File.OpenRead(file) : null;
            }

            ZipArchiveEntry entry = zip.Entries.FirstOrDefault(e => string.Equals(e.FullName.Replace('\\', '/'), ManifestPath, StringComparison.OrdinalIgnoreCase));
            return entry?.Open();
        }

        /// <summary>包里的全部文件，按相对路径排序（序数比较）。路径不安全或文件名不是 UTF-8 时抛 <see cref="ModPackageException"/>。</summary>
        internal List<ModSourceFile> Files()
        {
            var files = new List<ModSourceFile>();
            if (isFolder)
            {
                foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    string relative = file.Substring(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length + 1)
                        .Replace(Path.DirectorySeparatorChar, '/');
                    string full = file;
                    files.Add(new ModSourceFile(relative, () => File.OpenRead(full)));
                }
            }
            else
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (name.EndsWith("/", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    CheckEntryName(name);
                    ZipArchiveEntry captured = entry;
                    files.Add(new ModSourceFile(name, () => captured.Open()));
                }
            }

            files.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            return files;
        }

        /// <summary>
        /// 包的 MD5（十六进制小写）：<c>.cmod</c> 是文件本身；文件夹包按排好序的"相对路径 + 内容"整体计算，
        /// 改名、增删、改内容都会改变它，只改修改时间不会。
        /// </summary>
        internal static string Hash(string path, bool isFolder)
        {
            using MD5 md5 = MD5.Create();
            if (!isFolder)
            {
                using FileStream file = File.OpenRead(path);
                return ToHex(md5.ComputeHash(file));
            }

            string root = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            List<string> files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Select(f => f.Substring(root.Length + 1).Replace(Path.DirectorySeparatorChar, '/'))
                .OrderBy(f => f, StringComparer.Ordinal)
                .ToList();

            var buffer = new byte[81920];
            foreach (string relative in files)
            {
                byte[] name = Encoding.UTF8.GetBytes(relative + "\0");
                md5.TransformBlock(name, 0, name.Length, null, 0);
                using FileStream file = File.OpenRead(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
                byte[] length = BitConverter.GetBytes(file.Length);
                md5.TransformBlock(length, 0, length.Length, null, 0);
                int read;
                while ((read = file.Read(buffer, 0, buffer.Length)) > 0)
                {
                    md5.TransformBlock(buffer, 0, read, null, 0);
                }
            }

            md5.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return ToHex(md5.Hash);
        }

        public void Dispose()
        {
            zip?.Dispose();
            stream?.Dispose();
            zip = null;
            stream = null;
        }

        static string ToHex(byte[] bytes)
        {
            var text = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
            {
                text.Append(b.ToString("x2"));
            }

            return text.ToString();
        }

        /// <summary>包内路径必须是普通的相对路径，文件名还必须是 UTF-8 解出来的；不是时抛 <see cref="ModPackageException"/>。游戏内从 zip 安装时也用它查 zip 里的路径。</summary>
        internal static void CheckEntryName(string name)
        {
            if (name.IndexOf('\uFFFD') >= 0)
            {
                throw new ModPackageException($"The file name \"{name}\" is not valid UTF-8. Re-pack the package with UTF-8 file names (for example with 7-Zip).");
            }

            if (name.StartsWith("/", StringComparison.Ordinal) || name.Contains(':') || name.Split('/').Contains(".."))
            {
                throw new ModPackageException("Unsafe path in package: " + name);
            }
        }
    }

    /// <summary>包里的一个文件：包内相对路径（<c>/</c> 分隔）和打开它的方法。</summary>
    internal sealed class ModSourceFile
    {
        readonly Func<Stream> open;

        internal ModSourceFile(string path, Func<Stream> open)
        {
            Path = path;
            this.open = open;
        }

        internal string Path { get; }

        internal Stream Open() => open();

        internal byte[] ReadAll()
        {
            using Stream input = Open();
            using var output = new MemoryStream();
            input.CopyTo(output);
            return output.ToArray();
        }
    }
}
