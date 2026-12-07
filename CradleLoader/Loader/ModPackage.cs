using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Loader
{
    /// <summary>
    /// 一个模组包：游戏目录 <c>Mods/</c> 下的 <c>.cmod</c> 文件，或同结构的文件夹（开发时用）。
    /// 信息来自包里的 <c>About/About.xml</c>；禁用、清单有误或没加载成功的包也有一条记录。从 <see cref="ModulesAPI.Packages"/> 取。
    /// 包由预加载器在 BepInEx 扫描插件之前装好：代码进 <see cref="PluginDirectory"/>，素材和数据进各模块的内容目录。
    /// </summary>
    public sealed class ModPackage
    {
        internal ModPackage() { }

        /// <summary>唯一标识，同时是这个包生成的 BepInEx 插件的 GUID。About.xml 读不出来时为 null。</summary>
        public string Id { get; internal set; }

        /// <summary>展示名；About.xml 读不出来时是去掉后缀的文件名。</summary>
        public string Name { get; internal set; }

        /// <summary>版本号（<c>x.y.z</c>）；About.xml 读不出来时为 null。</summary>
        public string Version { get; internal set; }

        /// <summary>作者；没填时为 null。</summary>
        public string Author { get; internal set; }

        /// <summary>简介；没填时为 null。</summary>
        public string Description { get; internal set; }

        /// <summary>主页或发布页地址；没填时为 null。</summary>
        public string Url { get; internal set; }

        /// <summary>
        /// 这个包是给哪个游戏版本做的（完整版本号，如 <c>0.30i</c>）；null 表示不限。一个包只对应一个游戏版本，
        /// 不是当前游戏版本的包扫描时就被忽略，不会出现在列表里。
        /// </summary>
        public string GameVersion { get; internal set; }

        /// <summary>依赖的包或 BepInEx 插件。</summary>
        public IReadOnlyList<ModDependency> Dependencies { get; internal set; } = [];

        /// <summary>包在 <c>Mods/</c> 里的完整路径（<c>.cmod</c> 文件或文件夹）；禁用时带 <c>.disabled</c> 后缀。</summary>
        public string SourcePath { get; internal set; }

        /// <summary>是不是文件夹形式的包。</summary>
        public bool IsFolder { get; internal set; }

        /// <summary>包是否启用，即名字不带 <c>.disabled</c> 后缀。改动要重启游戏才生效。</summary>
        public bool Enabled { get; internal set; }

        /// <summary>本次启动的加载状态。</summary>
        public ModPackageState State { get; internal set; }

        /// <summary>没加载的原因（英文，一句话）；正常时为 null。禁用的包清单有误时也有，但它不算加载失败。</summary>
        public string Problem { get; internal set; }

        /// <summary>
        /// 这个包的插件目录 <c>BepInEx/plugins/CradleLoader.Mods/&lt;Id&gt;/</c>：包里 <c>Assemblies/</c> 的 dll 和生成的插件 dll（<c>cmod.&lt;Id&gt;.dll</c>）。
        /// 包没装（禁用、清单有误、加载失败）时为 null。
        /// </summary>
        public string PluginDirectory { get; internal set; }

        /// <summary>包里 <c>Res/</c> 装到的素材目录 <c>BepInEx/CradleLoader/content/Res/&lt;Id&gt;/</c>；包没装时为 null。包里没有 <c>Res/</c> 时目录不存在。</summary>
        public string ResDirectory => DataDirectoryOf(ModLayout.ResFolder);

        /// <summary>BepInEx 为这个包加载的插件；没加载时为 null。</summary>
        public PluginInfo Plugin { get; internal set; }

        /// <summary>从包的 <c>Assemblies/</c> 加载的程序集（BepInEx 加载了这个包之后才有）；没加载时为空。</summary>
        public IReadOnlyList<Assembly> Assemblies { get; internal set; } = [];

        /// <summary>没加载的原因分类，加载失败告知页用它给出本地化的一句话。</summary>
        internal ModProblemKind ProblemKind { get; set; }

        /// <summary>原因里涉及的对象（依赖的 Id、重名的插件名等）；没有时为 null。</summary>
        internal string ProblemSubject { get; set; }

        /// <summary>插件目录里属于这个包的 dll 的完整路径（不含生成的插件）。</summary>
        internal IReadOnlyList<string> AssemblyFiles { get; set; } = [];

        /// <summary>
        /// 包里 <c>Data/&lt;模块名&gt;/</c> 装到的目录 <c>BepInEx/CradleLoader/content/&lt;模块名&gt;/&lt;Id&gt;/</c>，由各模块自己去读；
        /// 包没装时为 null。包里没有这个模块的数据时目录不存在。
        /// </summary>
        public string DataDirectoryOf(string module)
        {
            if (string.IsNullOrEmpty(module))
            {
                throw new ArgumentException("A module name is required.", nameof(module));
            }

            return PluginDirectory == null ? null : ModLayout.ContentDirectoryOf(module, Id);
        }

        public override string ToString() => Id ?? Name ?? SourcePath;
    }

    /// <summary>About.xml 里声明的一项依赖。</summary>
    public sealed class ModDependency
    {
        internal ModDependency(string id, string versionRange)
        {
            Id = id;
            VersionRange = versionRange;
        }

        /// <summary>依赖的包 Id，或普通 BepInEx 插件的 GUID。</summary>
        public string Id { get; }

        /// <summary>版本范围（如 <c>&gt;=1.0.0</c>）；为 null 表示不限版本。</summary>
        public string VersionRange { get; }
    }

    /// <summary>模组包在本次启动中的状态。</summary>
    public enum ModPackageState
    {
        /// <summary>预加载器已装好，等 BepInEx 加载（这个包自己的 Awake 期间也是这个状态）。</summary>
        Pending,

        /// <summary>名字带 <c>.disabled</c>，没有加载。</summary>
        Disabled,

        /// <summary>About.xml 缺失或有误，或者 Id 和已加载的 BepInEx 插件重复。</summary>
        Invalid,

        /// <summary>在循环依赖上，或解包、生成插件时出错。</summary>
        Failed,

        /// <summary>BepInEx 没有加载它：缺依赖、依赖版本不符，或加载时出错。</summary>
        NotLoaded,

        /// <summary>已加载。</summary>
        Loaded,
    }
}
