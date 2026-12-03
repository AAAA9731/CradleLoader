using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CradleLoader.Loader.Packages
{
    /// <summary>读取并校验包里的 <c>About/About.xml</c>。只读清单，不解包。</summary>
    internal static class ModManifest
    {
        const string ManifestPath = "About/About.xml";

        /// <summary>完整的游戏版本号格式（如 <c>0.30i</c>），也用来识别包里的版本目录。</summary>
        internal static readonly Regex GameVersionPattern = new(@"^[0-9]+\.[0-9]+[a-z]\z");

        static readonly Regex IdPattern = new(@"^[a-zA-Z0-9._\-]+\z");
        static readonly char[] GameVersionSeparators = { ',', ' ', '\t', '\r', '\n' };

        /// <summary>
        /// 读清单并校验；全部通过后才把字段写进 <paramref name="package"/>，失败时 package 保持原样。
        /// 有问题时抛 <see cref="ModPackageException"/>，Message 即给玩家看的 Problem。
        /// </summary>
        internal static void Load(ModPackage package)
        {
            XDocument document = package.IsFolder ? ReadFolder(package.SourcePath) : ReadZip(package.SourcePath);
            XElement root = document.Root;
            if (root?.Name.LocalName != "Mod")
            {
                throw new ModPackageException("The root element must be <Mod>.");
            }

            string id = root.Attribute("Id")?.Value;
            if (id == null)
            {
                throw new ModPackageException("The Mod element has no Id attribute.");
            }
            if (!IsValidId(id))
            {
                throw new ModPackageException($"Id '{id}' is not valid. Use only letters, digits, '.', '_' and '-', and not only dots.");
            }
            if (IsReserved(id))
            {
                throw new ModPackageException($"Id '{id}' is reserved.");
            }

            string version = root.Attribute("Version")?.Value;
            if (version == null)
            {
                throw new ModPackageException("The Mod element has no Version attribute.");
            }
            if (!IsVersion(version))
            {
                throw new ModPackageException($"Version '{version}' is not a valid semantic version.");
            }

            List<string> gameVersions = ParseGameVersions(Text(root, "GameVersions"));
            List<ModDependency> dependencies = ParseDependencies(root.Element("Dependencies"), id);

            package.Id = id;
            package.Name = Text(root, "Name") ?? id;
            package.Version = version;
            package.Author = Text(root, "Author");
            package.Description = Text(root, "Description");
            package.Url = Text(root, "Url");
            package.GameVersions = gameVersions;
            package.Dependencies = dependencies;
        }

        static XDocument ReadFolder(string folder)
        {
            string path = Path.Combine(folder, "About", "About.xml");
            if (!File.Exists(path))
            {
                throw new ModPackageException("About/About.xml not found.");
            }

            using FileStream stream = File.OpenRead(path);
            return XDocument.Load(stream);
        }

        static XDocument ReadZip(string file)
        {
            try
            {
                using FileStream stream = File.OpenRead(file);
                using var zip = new ZipArchive(stream, ZipArchiveMode.Read, false, Encoding.UTF8);
                ZipArchiveEntry entry = zip.Entries.FirstOrDefault(e => string.Equals(e.FullName.Replace('\\', '/'), ManifestPath, StringComparison.OrdinalIgnoreCase));
                if (entry == null)
                {
                    throw new ModPackageException("About/About.xml not found.");
                }

                using Stream manifest = entry.Open();
                return XDocument.Load(manifest);
            }
            catch (InvalidDataException ex)
            {
                throw new ModPackageException("The package is not a valid zip file: " + ex.Message, ex);
            }
        }

        static List<string> ParseGameVersions(string text)
        {
            var versions = new List<string>();
            foreach (string item in (text ?? string.Empty).Split(GameVersionSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!GameVersionPattern.IsMatch(item))
                {
                    throw new ModPackageException($"GameVersions entry '{item}' is not a full game version such as 0.30i.");
                }

                versions.Add(item);
            }

            return versions;
        }

        static List<ModDependency> ParseDependencies(XElement block, string ownId)
        {
            var dependencies = new List<ModDependency>();
            if (block == null)
            {
                return dependencies;
            }

            foreach (XElement mod in block.Elements("Mod"))
            {
                string id = mod.Attribute("Id")?.Value;
                if (id == null)
                {
                    throw new ModPackageException("A dependency has no Id attribute.");
                }
                if (!IsValidId(id))
                {
                    throw new ModPackageException($"Dependency Id '{id}' is not valid. Use only letters, digits, '.', '_' and '-', and not only dots.");
                }
                if (string.Equals(id, ownId, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ModPackageException($"The mod cannot depend on itself ('{id}').");
                }

                string minVersion = mod.Attribute("MinVersion")?.Value;
                if (minVersion != null && !IsVersion(minVersion))
                {
                    throw new ModPackageException($"MinVersion '{minVersion}' of dependency '{id}' is not a valid semantic version.");
                }

                dependencies.Add(new ModDependency(id, minVersion == null ? null : ">=" + minVersion));
            }

            return dependencies;
        }

        /// <summary>子元素的文本，去掉首尾空白；没写或为空时为 null。</summary>
        static string Text(XElement root, string name)
        {
            string text = root.Element(name)?.Value.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        /// <summary>Id 同时可能是缓存目录名，所以不能只由点组成（".."、"."）。</summary>
        static bool IsValidId(string id) => IdPattern.IsMatch(id) && id.Trim('.').Length > 0;

        static bool IsReserved(string id)
            => string.Equals(id, "CradleLoader", StringComparison.OrdinalIgnoreCase)
               || string.Equals(id, "aic", StringComparison.OrdinalIgnoreCase);

        static bool IsVersion(string text) => SemanticVersioning.Version.TryParse(text, out SemanticVersioning.Version _);
    }
}
