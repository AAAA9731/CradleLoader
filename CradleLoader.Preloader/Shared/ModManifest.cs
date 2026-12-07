using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CradleLoader.Loader.Packages
{
    /// <summary>Reads and validates <c>About/About.xml</c> in a package. Reads the manifest only, without unpacking.</summary>
    internal static class ModManifest
    {
        /// <summary>Full game version format (e.g. <c>0.30i</c>).</summary>
        internal static readonly Regex GameVersionPattern = new(@"^[0-9]+\.[0-9]+[a-z]\z");

        static readonly Regex IdPattern = new(@"^[a-zA-Z0-9._\-]+\z");

        /// <summary>
        /// Reads and validates the manifest in the package (<see cref="ModPackageRecord.SourcePath"/>); fields are written into <paramref name="package"/> only after everything passes, and package is unchanged on failure.
        /// Throws <see cref="ModPackageException"/> on problems; its Message is the Problem shown to the player.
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
        /// Reads and validates the manifest from an already open About.xml, with the same rules as <see cref="Load(ModPackageRecord)"/> (used by in-game zip install, where the manifest is still inside the zip).
        /// Throws <see cref="System.Xml.XmlException"/> when the XML itself cannot be read; the caller adds the "About/About.xml: " prefix.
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

        /// <summary>Text of a child element with surrounding whitespace trimmed; null when missing or empty.</summary>
        static string Text(XElement root, string name)
        {
            string text = root.Element(name)?.Value.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        /// <summary>
        /// The Id is also the name of the plugin folder and content folder, so it cannot end with a dot: Windows strips trailing dots from folder names,
        /// so the installed folder name would not match the Id and would be deleted as leftover on every launch. This also excludes names made only of dots ("." and "..").
        /// </summary>
        static bool IsValidId(string id) => IdPattern.IsMatch(id) && !id.EndsWith(".", StringComparison.Ordinal);

        static bool IsReserved(string id)
            => string.Equals(id, ModLayout.LoaderGuid, StringComparison.OrdinalIgnoreCase)
               || string.Equals(id, "aic", StringComparison.OrdinalIgnoreCase);

        static bool IsVersion(string text) => SemanticVersioning.Version.TryParse(text, out SemanticVersioning.Version _);
    }
}
