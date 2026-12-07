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
    /// Contents of a mod package: a <c>.cmod</c> (zip) or a folder with the same layout. Lists files by in-package relative path (<c>/</c>-separated)
    /// regardless of the form; in-package paths are checked when listed and cannot point outside the package. Dispose after use (a zip must close its file).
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

        /// <summary>Opens a package; throws <see cref="ModPackageException"/> when it is not a valid zip.</summary>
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

        /// <summary>Opens <c>About/About.xml</c> (case-insensitive); returns null when missing.</summary>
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

        /// <summary>All files in the package, sorted by relative path (ordinal). Throws <see cref="ModPackageException"/> when a path is unsafe or a file name is not UTF-8.</summary>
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
        /// MD5 of the package (lowercase hex): for <c>.cmod</c>, the file itself; for folder packages, computed over the sorted "relative path + content" as a whole,
        /// so renames, additions, deletions and content changes all change it, while modification times do not.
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

        /// <summary>In-package paths must be plain relative paths, and file names must be decoded from UTF-8; throws <see cref="ModPackageException"/> otherwise. In-game zip install also uses it to check paths in the zip.</summary>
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

    /// <summary>A file in the package: in-package relative path (<c>/</c>-separated) and a way to open it.</summary>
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
