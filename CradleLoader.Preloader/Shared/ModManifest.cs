using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CradleLoader.Loader.Packages
{
    /// <summary>读取并校验包里的 <c>About/About.xml</c>。只读清单，不解包。</summary>
    internal static class ModManifest
    {
        /// <summary>完整的游戏版本号格式（如 <c>0.30i</c>）。</summary>
        internal static readonly Regex GameVersionPattern = new(@"^[0-9]+\.[0-9]+[a-z]\z");

        static readonly Regex IdPattern = new(@"^[a-zA-Z0-9._\-]+\z");

        /// <summary>
        /// 读包（<see cref="ModPackageRecord.SourcePath"/>）里的清单并校验；全部通过后才把字段写进 <paramref name="package"/>，失败时 package 保持原样。
        /// 有问题时抛 <see cref="ModPackageException"/>，Message 即给玩家看的 Problem。
        /// </summary>
        internal static void Load(ModPackageRecord package)
        {
            using ModSource source = ModSource.Open(package.SourcePath, package.IsFolder);
            using Stream manifest = source.OpenManifest();
            if (manifest == null)
            {
                throw new ModPackageException("About/About.xml not found.");
            }

            Load(manifest, package);
        }

        /// <summary>
        /// 从已经打开的 About.xml 读清单并校验，规则同 <see cref="Load(ModPackageRecord)"/>（游戏内从 zip 安装时用：清单还在 zip 里）。
        /// XML 本身读不出时抛 <see cref="System.Xml.XmlException"/>，调用方自己加上"About/About.xml: "前缀。
        /// </summary>
        internal static void Load(Stream manifest, ModPackageRecord package)
        {
            XDocument document = XDocument.Load(manifest);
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
                throw new ModPackageException($"Id '{id}' is not valid. Use only letters, digits, '.', '_' and '-', and do not end it with '.' (Windows drops a trailing dot from folder names).");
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

            if (root.Element("GameVersions") != null)
            {
                throw new ModPackageException("GameVersions is not supported: a package is made for one game version, write a single <GameVersion> (for example 0.30i).");
            }

            string gameVersion = Text(root, "GameVersion");
            if (gameVersion != null && !GameVersionPattern.IsMatch(gameVersion))
            {
                throw new ModPackageException($"GameVersion '{gameVersion}' is not a single full game version such as 0.30i.");
            }

            List<ModDependencyRecord> dependencies = ParseDependencies(root.Element("Dependencies"), id);

            package.Id = id;
            package.Name = Text(root, "Name") ?? id;
            package.Version = version;
            package.Author = Text(root, "Author");
            package.Description = Text(root, "Description");
            package.Url = Text(root, "Url");
            package.GameVersion = gameVersion;
            package.Dependencies.Clear();
            package.Dependencies.AddRange(dependencies);
        }

        static List<ModDependencyRecord> ParseDependencies(XElement block, string ownId)
        {
            var dependencies = new List<ModDependencyRecord>();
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
                    throw new ModPackageException($"Dependency Id '{id}' is not valid. Use only letters, digits, '.', '_' and '-', and do not end it with '.'.");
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

                dependencies.Add(new ModDependencyRecord(id, minVersion == null ? null : ">=" + minVersion));
            }

            return dependencies;
        }

        /// <summary>子元素的文本，去掉首尾空白；没写或为空时为 null。</summary>
        static string Text(XElement root, string name)
        {
            string text = root.Element(name)?.Value.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        /// <summary>
        /// Id 同时是插件目录和内容目录的名字，所以不能以点结尾：Windows 会把目录名末尾的点去掉，
        /// 装好的目录名就和 Id 对不上，每次启动都会被当成残留删掉。只由点组成的（"."、".."）也就一并排除了。
        /// </summary>
        static bool IsValidId(string id) => IdPattern.IsMatch(id) && !id.EndsWith(".", StringComparison.Ordinal);

        static bool IsReserved(string id)
            => string.Equals(id, ModLayout.LoaderGuid, StringComparison.OrdinalIgnoreCase)
               || string.Equals(id, "aic", StringComparison.OrdinalIgnoreCase);

        static bool IsVersion(string text) => SemanticVersioning.Version.TryParse(text, out SemanticVersioning.Version _);
    }
}
