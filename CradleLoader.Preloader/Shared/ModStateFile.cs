using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// State file <c>BepInEx/CradleLoader/mods-state.xml</c>: on every launch the preloader writes each package it scanned and the result,
    /// CradleLoader reads it in Awake to build the mod package list, and on the next launch the preloader uses it to decide which packages are unchanged and which to delete.
    /// Shared source file between the preloader and CradleLoader.
    /// </summary>
    internal static class ModStateFile
    {
        /// <summary>Format version; an unknown format is treated as "no previous record" (everything is reinstalled).</summary>
        internal const string Format = "1";

        /// <summary>Reads the state file; returns null when the file is missing, malformed or unreadable.</summary>
        internal static ModsState Read(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            XElement root;
            using (FileStream stream = File.OpenRead(path))
            {
                root = XDocument.Load(stream).Root;
            }

            if (root?.Name.LocalName != "ModsState" || (string)root.Attribute("Format") != Format)
            {
                return null;
            }

            var state = new ModsState
            {
                Loader = (string)root.Attribute("Loader"),
                GameVersion = (string)root.Attribute("GameVersion"),
                ProcessId = (int?)root.Attribute("ProcessId") ?? 0,
                GameVersionMismatch = (bool?)root.Attribute("GameVersionMismatch") ?? false,
            };

            foreach (XElement element in root.Elements("Package"))
            {
                state.Packages.Add(ReadPackage(element));
            }

            // State files written by older versions lack this section, which reads as no plugin records.
            foreach (XElement element in root.Elements("PluginFile"))
            {
                state.Plugins.Add(ReadPluginFile(element));
            }

            return state;
        }

        /// <summary>Writes the state file: writes a temp file and then replaces, so an error halfway never leaves half a file.</summary>
        internal static void Write(string path, ModsState state)
        {
            var root = new XElement("ModsState",
                new XAttribute("Format", Format),
                new XAttribute("Loader", state.Loader ?? ""),
                new XAttribute("GameVersion", state.GameVersion ?? ""),
                new XAttribute("ProcessId", state.ProcessId),
                new XAttribute("Time", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
            if (state.GameVersionMismatch)
            {
                root.Add(new XAttribute("GameVersionMismatch", true));
            }

            foreach (ModPackageRecord package in state.Packages)
            {
                root.Add(WritePackage(package));
            }

            foreach (PluginFileRecord plugin in state.Plugins)
            {
                root.Add(WritePluginFile(plugin));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
            using (XmlWriter writer = XmlWriter.Create(temp, settings))
            {
                new XDocument(root).Save(writer);
            }

            // When the old file exists, File.Replace swaps it in one step on the same volume and keeps the old file intact on failure (delete-then-move would leave no state file if it failed in between).
            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }

        static ModPackageRecord ReadPackage(XElement element)
        {
            var package = new ModPackageRecord
            {
                SourcePath = (string)element.Attribute("Source"),
                IsFolder = (bool?)element.Attribute("Folder") ?? false,
                Enabled = (bool?)element.Attribute("Enabled") ?? false,
                State = ParseEnum(element.Attribute("State"), ModRecordState.Invalid),
                Id = (string)element.Attribute("Id"),
                Version = (string)element.Attribute("Version"),
                GameVersion = (string)element.Attribute("GameVersion"),
                Name = (string)element.Element("Name"),
                Author = (string)element.Element("Author"),
                Description = (string)element.Element("Description"),
                Url = (string)element.Element("Url"),
            };

            foreach (XElement dependency in element.Elements("Dependency"))
            {
                package.Dependencies.Add(new ModDependencyRecord((string)dependency.Attribute("Id"), (string)dependency.Attribute("Range")));
            }

            XElement problem = element.Element("Problem");
            if (problem != null)
            {
                package.ProblemKind = ParseEnum(problem.Attribute("Kind"), ModProblemKind.Other);
                package.ProblemSubject = (string)problem.Attribute("Subject");
                package.Problem = problem.Value;
            }

            XElement install = element.Element("Install");
            if (install != null)
            {
                package.Install = new ModInstallRecord { Hash = (string)install.Attribute("Hash") };
                package.Install.Assemblies.AddRange(install.Elements("Assembly").Select(e => e.Value));
                package.Install.SkippedAssemblies.AddRange(install.Elements("SkippedAssembly").Select(e => e.Value));
                package.Install.Directories.AddRange(install.Elements("Directory").Select(e => e.Value));
                package.Install.Files.AddRange(install.Elements("File").Select(e => e.Value));
            }

            return package;
        }

        static XElement WritePackage(ModPackageRecord package)
        {
            var element = new XElement("Package",
                new XAttribute("Source", package.SourcePath ?? ""),
                new XAttribute("Folder", package.IsFolder),
                new XAttribute("Enabled", package.Enabled),
                new XAttribute("State", package.State));
            AddAttribute(element, "Id", package.Id);
            AddAttribute(element, "Version", package.Version);
            AddAttribute(element, "GameVersion", package.GameVersion);

            // Free text goes in elements: line breaks in attribute values read back as spaces.
            AddElement(element, "Name", package.Name);
            AddElement(element, "Author", package.Author);
            AddElement(element, "Description", package.Description);
            AddElement(element, "Url", package.Url);

            foreach (ModDependencyRecord dependency in package.Dependencies)
            {
                var item = new XElement("Dependency", new XAttribute("Id", dependency.Id));
                AddAttribute(item, "Range", dependency.VersionRange);
                element.Add(item);
            }

            if (package.Problem != null || package.ProblemKind != ModProblemKind.None)
            {
                var problem = new XElement("Problem", new XAttribute("Kind", package.ProblemKind), package.Problem ?? "");
                AddAttribute(problem, "Subject", package.ProblemSubject);
                element.Add(problem);
            }

            if (package.Install != null)
            {
                var install = new XElement("Install", new XAttribute("Hash", package.Install.Hash ?? ""));
                install.Add(package.Install.Assemblies.Select(a => new XElement("Assembly", a)));
                install.Add(package.Install.SkippedAssemblies.Select(a => new XElement("SkippedAssembly", a)));
                install.Add(package.Install.Directories.Select(d => new XElement("Directory", d)));
                install.Add(package.Install.Files.Select(f => new XElement("File", f)));
                element.Add(install);
            }

            return element;
        }

        static void AddAttribute(XElement element, string name, string value)
        {
            if (value != null)
            {
                element.Add(new XAttribute(name, value));
            }
        }

        static PluginFileRecord ReadPluginFile(XElement element)
        {
            var file = new PluginFileRecord
            {
                RelativePath = (string)element.Attribute("Path"),
                Enabled = (bool?)element.Attribute("Enabled") ?? true,
                Problem = (string)element.Element("Problem"),
            };
            foreach (XElement pluginElement in element.Elements("Plugin"))
            {
                var plugin = new PluginRecord
                {
                    Guid = (string)pluginElement.Attribute("Guid"),
                    Name = (string)pluginElement.Attribute("Name"),
                    Version = (string)pluginElement.Attribute("Version"),
                };
                foreach (XElement dependency in pluginElement.Elements("Dependency"))
                {
                    plugin.Dependencies.Add(new PluginDependencyRecord
                    {
                        Guid = (string)dependency.Attribute("Guid"),
                        Soft = (bool?)dependency.Attribute("Soft") ?? false,
                        VersionRange = (string)dependency.Attribute("Range"),
                    });
                }

                file.Plugins.Add(plugin);
            }

            return file;
        }

        static XElement WritePluginFile(PluginFileRecord file)
        {
            var element = new XElement("PluginFile",
                new XAttribute("Path", file.RelativePath ?? ""),
                new XAttribute("Enabled", file.Enabled));
            foreach (PluginRecord plugin in file.Plugins)
            {
                var pluginElement = new XElement("Plugin");
                AddAttribute(pluginElement, "Guid", plugin.Guid);
                AddAttribute(pluginElement, "Name", plugin.Name);
                AddAttribute(pluginElement, "Version", plugin.Version);
                foreach (PluginDependencyRecord dependency in plugin.Dependencies)
                {
                    var item = new XElement("Dependency", new XAttribute("Guid", dependency.Guid ?? ""));
                    if (dependency.Soft)
                    {
                        item.Add(new XAttribute("Soft", true));
                    }

                    AddAttribute(item, "Range", dependency.VersionRange);
                    pluginElement.Add(item);
                }

                element.Add(pluginElement);
            }

            AddElement(element, "Problem", file.Problem);
            return element;
        }

        static void AddElement(XElement element, string name, string value)
        {
            if (value != null)
            {
                element.Add(new XElement(name, value));
            }
        }

        static T ParseEnum<T>(XAttribute attribute, T fallback) where T : struct
            => attribute != null && Enum.TryParse(attribute.Value, out T value) ? value : fallback;
    }

    /// <summary>Sorting result of one launch.</summary>
    internal sealed class ModsState
    {
        /// <summary>The preloader that wrote this state: version, target game version, BepInEx version, generation format. All packages are reinstalled when it changes.</summary>
        internal string Loader;

        /// <summary>The current game version according to the preloader.</summary>
        internal string GameVersion;

        /// <summary>Id of the game process that wrote this state; CradleLoader uses it to tell whether the preloader ran this launch.</summary>
        internal int ProcessId;

        /// <summary>The preloader found it was not compiled for the running game version: no packages were installed this launch, and last time's were all deleted.</summary>
        internal bool GameVersionMismatch;

        /// <summary>Packages scanned this launch, sorted by file name in <c>Mods/</c>; packages for other game versions and older packages with the same Id are not included.</summary>
        internal readonly List<ModPackageRecord> Packages = new List<ModPackageRecord>();

        /// <summary>Ordinary BepInEx plugin dlls under <c>BepInEx/plugins/</c> (including disabled ones), sorted by relative path; CradleLoader itself and plugins generated for mod packages are not included.</summary>
        internal readonly List<PluginFileRecord> Plugins = new List<PluginFileRecord>();
    }

    /// <summary>
    /// A plugin dll under <c>BepInEx/plugins/</c> (excluding CradleLoader itself and plugins generated for mod packages), scanned by the preloader on every launch.
    /// The mod manager can only enable or disable a whole dll: disabling renames it to <c>.dll.disabled</c>, and BepInEx only loads <c>*.dll</c>.
    /// </summary>
    internal sealed class PluginFileRecord
    {
        /// <summary>Path relative to <c>BepInEx/plugins/</c> (<c>/</c>-separated), recorded by the enabled file name: ends with <c>.dll</c>, without <c>.disabled</c>.</summary>
        internal string RelativePath;

        /// <summary>Whether the file is currently <c>.dll</c> (enabled) or <c>.dll.disabled</c> (disabled).</summary>
        internal bool Enabled;

        /// <summary>Classes in the dll with <c>[BepInPlugin]</c>; empty when the dll cannot be read.</summary>
        internal readonly List<PluginRecord> Plugins = new List<PluginRecord>();

        /// <summary>Reason the dll could not be read or this launch's enable/disable request failed (a full English sentence); null when none.</summary>
        internal string Problem;
    }

    /// <summary>A BepInEx plugin in the dll: the three fields of <c>[BepInPlugin]</c> and its <c>[BepInDependency]</c> entries.</summary>
    internal sealed class PluginRecord
    {
        internal string Guid;
        internal string Name;
        internal string Version;
        internal readonly List<PluginDependencyRecord> Dependencies = new List<PluginDependencyRecord>();
    }

    /// <summary>One <c>[BepInDependency]</c> of a plugin.</summary>
    internal sealed class PluginDependencyRecord
    {
        internal string Guid;

        /// <summary>Soft dependency: the plugin still loads without it.</summary>
        internal bool Soft;

        /// <summary>Version range (e.g. <c>&gt;=1.0.0</c>); null means any.</summary>
        internal string VersionRange;
    }

    /// <summary>Result of processing one package during preload.</summary>
    internal enum ModRecordState
    {
        /// <summary>Name has <c>.disabled</c>, not installed; manifest errors also land here (the reason is still recorded) and do not count as failures.</summary>
        Disabled,

        /// <summary>About.xml of an enabled package is missing or invalid; not installed.</summary>
        Invalid,

        /// <summary>On a dependency cycle, or an error while unpacking or generating the plugin; not installed.</summary>
        Failed,

        /// <summary>Installed, waiting for BepInEx to load it.</summary>
        Installed,
    }

    /// <summary>Category of the reason a package did not load; the title screen's load failure notice uses it to give a localized sentence.</summary>
    internal enum ModProblemKind
    {
        None,

        /// <summary>About.xml missing or invalid.</summary>
        Manifest,

        /// <summary>Id clashes with an installed ordinary BepInEx plugin; Subject is that plugin's name.</summary>
        IdConflict,

        /// <summary>On a dependency cycle.</summary>
        Cycle,

        /// <summary>Error while unpacking or generating the plugin.</summary>
        Install,

        /// <summary>Missing dependency; Subject is the dependency's Id.</summary>
        MissingDependency,

        /// <summary>Dependency version mismatch; Subject is the dependency's Id.</summary>
        DependencyVersion,

        /// <summary>A dependency package did not load itself; Subject is the dependency's Id.</summary>
        DependencyNotLoaded,

        /// <summary>Other reasons (BepInEx did not load the generated plugin, etc.).</summary>
        Other,
    }

    /// <summary>Manifest info and processing result of one package.</summary>
    internal sealed class ModPackageRecord
    {
        /// <summary>Full path in <c>Mods/</c> (a <c>.cmod</c> file or a folder).</summary>
        internal string SourcePath;
        internal bool IsFolder;
        internal bool Enabled;

        internal string Id;
        internal string Name;
        internal string Version;
        internal string Author;
        internal string Description;
        internal string Url;
        internal string GameVersion;
        internal readonly List<ModDependencyRecord> Dependencies = new List<ModDependencyRecord>();

        internal ModRecordState State;

        /// <summary>Reason it was not installed (English, one sentence); null when fine.</summary>
        internal string Problem;
        internal ModProblemKind ProblemKind;
        internal string ProblemSubject;

        /// <summary>Installed output; null when not installed.</summary>
        internal ModInstallRecord Install;

        internal void Fail(ModRecordState state, ModProblemKind kind, string problem, string subject = null)
        {
            State = state;
            ProblemKind = kind;
            Problem = problem;
            ProblemSubject = subject;
            Install = null;
        }
    }

    /// <summary>One dependency from About.xml.</summary>
    internal sealed class ModDependencyRecord
    {
        internal ModDependencyRecord(string id, string versionRange)
        {
            Id = id;
            VersionRange = versionRange;
        }

        internal string Id { get; }

        /// <summary>BepInEx version range (e.g. <c>&gt;=1.0.0</c>); null means any.</summary>
        internal string VersionRange { get; }
    }

    /// <summary>Output list of one installed package.</summary>
    internal sealed class ModInstallRecord
    {
        /// <summary>MD5 of the package (the .cmod file itself; folder packages are computed over relative paths and contents as a whole).</summary>
        internal string Hash;

        /// <summary>File names of the package's assemblies copied into the plugin folder (e.g. <c>HatMod.dll</c>), excluding the generated plugin.</summary>
        internal readonly List<string> Assemblies = new List<string>();

        /// <summary>Names (without extension) of assemblies not copied into the plugin folder because an assembly with the same name is provided elsewhere.</summary>
        internal readonly List<string> SkippedAssemblies = new List<string>();

        /// <summary>Folders owned by this package (relative to the BepInEx root): the plugin folder and each module's content folder; deleted whole when the package is removed.</summary>
        internal readonly List<string> Directories = new List<string>();

        /// <summary>All output files (relative to the BepInEx root); a reinstall happens if any is missing.</summary>
        internal readonly List<string> Files = new List<string>();
    }
}
