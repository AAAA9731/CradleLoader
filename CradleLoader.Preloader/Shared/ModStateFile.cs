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
    /// 状态文件 <c>BepInEx/CradleLoader/mods-state.xml</c>：预加载器每次启动写一遍本次扫描到的每个包和处理结果，
    /// CradleLoader 本体在 Awake 读它建模组包列表；下次启动时预加载器再用它判断哪些包没变、哪些要删。
    /// 预加载器与本体共用这一份源文件。
    /// </summary>
    internal static class ModStateFile
    {
        /// <summary>格式版本；不认识的格式按"没有上次的记录"处理（全部重装）。</summary>
        internal const string Format = "1";

        /// <summary>读状态文件；文件不存在、格式不对或读不出来时返回 null。</summary>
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

            // 旧版本写的状态文件没有这一节，读出来就是没有插件记录。
            foreach (XElement element in root.Elements("PluginFile"))
            {
                state.Plugins.Add(ReadPluginFile(element));
            }

            return state;
        }

        /// <summary>写状态文件：先写临时文件再替换，写到一半出错不会留下半个文件。</summary>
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

            // 旧文件在时用 File.Replace，同一卷上一步换过去，失败时旧文件还完整（先删再移，中间出错就没有状态文件了）。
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

            // 自由文本放元素里：属性值里的换行读回来会变成空格。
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

    /// <summary>一次启动的整理结果。</summary>
    internal sealed class ModsState
    {
        /// <summary>写这份状态的预加载器：版本、编译时针对的游戏版本、BepInEx 版本、生成格式。变了就把所有包重装一遍。</summary>
        internal string Loader;

        /// <summary>预加载器认定的当前游戏版本。</summary>
        internal string GameVersion;

        /// <summary>写这份状态的游戏进程 Id；CradleLoader 据此判断预加载器本次启动是否运行过。</summary>
        internal int ProcessId;

        /// <summary>预加载器发现自己不是为正在运行的游戏版本编译的：本次没有装任何包，上次装的也都删了。</summary>
        internal bool GameVersionMismatch;

        /// <summary>本次扫描到的包，按 <c>Mods/</c> 里的文件名排序；别的游戏版本的包、同 Id 里较旧的包不在其中。</summary>
        internal readonly List<ModPackageRecord> Packages = new List<ModPackageRecord>();

        /// <summary><c>BepInEx/plugins/</c> 下的普通 BepInEx 插件 dll（含禁用的），按相对路径排序；CradleLoader 自己和模组包生成的不在其中。</summary>
        internal readonly List<PluginFileRecord> Plugins = new List<PluginFileRecord>();
    }

    /// <summary>
    /// <c>BepInEx/plugins/</c> 下的一个插件 dll（CradleLoader 自己和模组包生成的除外），预加载器每次启动时扫描。
    /// 模组管理页里只能整个 dll 启用或禁用：禁用就是改名成 <c>.dll.disabled</c>，BepInEx 只加载 <c>*.dll</c>。
    /// </summary>
    internal sealed class PluginFileRecord
    {
        /// <summary>相对 <c>BepInEx/plugins/</c> 的路径（<c>/</c> 分隔），按启用时的文件名记：以 <c>.dll</c> 结尾，不带 <c>.disabled</c>。</summary>
        internal string RelativePath;

        /// <summary>文件现在是 <c>.dll</c>（启用）还是 <c>.dll.disabled</c>（禁用）。</summary>
        internal bool Enabled;

        /// <summary>dll 里带 <c>[BepInPlugin]</c> 的类；读不出 dll 时为空。</summary>
        internal readonly List<PluginRecord> Plugins = new List<PluginRecord>();

        /// <summary>读不出这个 dll、或者这次启动执行启停请求失败时的原因（英文整句）；没有时为 null。</summary>
        internal string Problem;
    }

    /// <summary>dll 里的一个 BepInEx 插件：<c>[BepInPlugin]</c> 的三项和它的 <c>[BepInDependency]</c>。</summary>
    internal sealed class PluginRecord
    {
        internal string Guid;
        internal string Name;
        internal string Version;
        internal readonly List<PluginDependencyRecord> Dependencies = new List<PluginDependencyRecord>();
    }

    /// <summary>插件的一项 <c>[BepInDependency]</c>。</summary>
    internal sealed class PluginDependencyRecord
    {
        internal string Guid;

        /// <summary>软依赖：缺了它插件照样加载。</summary>
        internal bool Soft;

        /// <summary>版本范围（如 <c>&gt;=1.0.0</c>）；null 表示不限。</summary>
        internal string VersionRange;
    }

    /// <summary>预加载阶段对一个包的处理结果。</summary>
    internal enum ModRecordState
    {
        /// <summary>名字带 <c>.disabled</c>，没有装；清单有误也归这里（原因照记），不算失败。</summary>
        Disabled,

        /// <summary>启用的包 About.xml 缺失或有误，没有装。</summary>
        Invalid,

        /// <summary>在循环依赖上，或解包、生成插件时出错，没有装。</summary>
        Failed,

        /// <summary>已装好，等 BepInEx 加载。</summary>
        Installed,
    }

    /// <summary>没加载的原因分类；标题画面的加载失败告知页按它给出本地化的一句话。</summary>
    internal enum ModProblemKind
    {
        None,

        /// <summary>About.xml 缺失或有误。</summary>
        Manifest,

        /// <summary>Id 和已安装的普通 BepInEx 插件重复；Subject 是那个插件的名字。</summary>
        IdConflict,

        /// <summary>在循环依赖上。</summary>
        Cycle,

        /// <summary>解包或生成插件时出错。</summary>
        Install,

        /// <summary>缺少依赖；Subject 是依赖的 Id。</summary>
        MissingDependency,

        /// <summary>依赖的版本不符；Subject 是依赖的 Id。</summary>
        DependencyVersion,

        /// <summary>依赖的包自己没加载；Subject 是依赖的 Id。</summary>
        DependencyNotLoaded,

        /// <summary>其它原因（BepInEx 没加载生成的插件等）。</summary>
        Other,
    }

    /// <summary>一个包的清单信息与处理结果。</summary>
    internal sealed class ModPackageRecord
    {
        /// <summary><c>Mods/</c> 里的完整路径（<c>.cmod</c> 文件或文件夹）。</summary>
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

        /// <summary>没装的原因（英文，一句话）；正常时为 null。</summary>
        internal string Problem;
        internal ModProblemKind ProblemKind;
        internal string ProblemSubject;

        /// <summary>装好的产物；没装时为 null。</summary>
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

    /// <summary>About.xml 里的一项依赖。</summary>
    internal sealed class ModDependencyRecord
    {
        internal ModDependencyRecord(string id, string versionRange)
        {
            Id = id;
            VersionRange = versionRange;
        }

        internal string Id { get; }

        /// <summary>BepInEx 的版本范围（如 <c>&gt;=1.0.0</c>）；null 表示不限。</summary>
        internal string VersionRange { get; }
    }

    /// <summary>一个包装好后的产物清单。</summary>
    internal sealed class ModInstallRecord
    {
        /// <summary>包的 MD5（.cmod 文件本身；文件夹包按相对路径与内容整体计算）。</summary>
        internal string Hash;

        /// <summary>放进插件目录的包内程序集文件名（如 <c>HatMod.dll</c>），不含生成的插件。</summary>
        internal readonly List<string> Assemblies = new List<string>();

        /// <summary>因同名程序集已由别处提供而没放进插件目录的程序集名（不含扩展名）。</summary>
        internal readonly List<string> SkippedAssemblies = new List<string>();

        /// <summary>这个包独占的目录（相对 BepInEx 根目录）：插件目录和各模块的内容目录；删包时整个删掉。</summary>
        internal readonly List<string> Directories = new List<string>();

        /// <summary>产出的全部文件（相对 BepInEx 根目录）；有一个不见了就重装。</summary>
        internal readonly List<string> Files = new List<string>();
    }
}
