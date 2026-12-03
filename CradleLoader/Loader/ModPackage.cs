using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;

namespace CradleLoader.Loader
{
    /// <summary>
    /// 一个模组包：游戏目录 <c>Mods/</c> 下的 <c>.cmod</c> 文件，或同结构的文件夹（开发时用）。
    /// 信息来自包里的 <c>About/About.xml</c>；禁用、清单有误或没加载成功的包也有一条记录。从 <see cref="ModulesAPI.Packages"/> 取。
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

        /// <summary>支持的游戏版本（完整版本号），如 <c>0.30i</c>；为空表示不限。</summary>
        public IReadOnlyList<string> GameVersions { get; internal set; } = [];

        /// <summary>依赖的包或 BepInEx 插件。</summary>
        public IReadOnlyList<ModDependency> Dependencies { get; internal set; } = [];

        /// <summary>包在 <c>Mods/</c> 里的完整路径（<c>.cmod</c> 文件或文件夹）；禁用时带 <c>.disabled</c> 后缀。</summary>
        public string SourcePath { get; internal set; }

        /// <summary>是不是文件夹形式的包。</summary>
        public bool IsFolder { get; internal set; }

        /// <summary>名字不带 <c>.disabled</c> 后缀；改动要重启游戏才生效。</summary>
        public bool Enabled { get; internal set; }

        /// <summary>本次启动的加载状态。</summary>
        public ModPackageState State { get; internal set; }

        /// <summary>没加载的原因（英文，一句话）；正常时为 null。</summary>
        public string Problem { get; internal set; }

        /// <summary>解包后的根目录（<c>BepInEx/CradleLoader/cmod/&lt;Id&gt;/</c>，已叠好当前游戏版本的目录）；没解包时为 null。</summary>
        public string RootDirectory { get; internal set; }

        /// <summary>包里的代码目录；没解包时为 null。</summary>
        public string AssembliesDirectory => Sub("Assemblies");

        /// <summary>包里的数据目录；没解包时为 null。</summary>
        public string DataDirectory => Sub("Data");

        /// <summary>包里的素材目录；没解包时为 null。</summary>
        public string ResDirectory => Sub("Res");

        /// <summary>BepInEx 为这个包加载的插件；没加载时为 null。</summary>
        public PluginInfo Plugin { get; internal set; }

        /// <summary>从包的 <c>Assemblies/</c> 加载的程序集；没加载时为空。</summary>
        public IReadOnlyList<Assembly> Assemblies { get; internal set; } = [];

        string Sub(string name) => RootDirectory == null ? null : Path.Combine(RootDirectory, name);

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
        /// <summary>等待加载。</summary>
        Pending,

        /// <summary>名字带 <c>.disabled</c>，没有加载。</summary>
        Disabled,

        /// <summary>About.xml 缺失或有误，或者 Id 和别的包、已加载的 BepInEx 插件重复。</summary>
        Invalid,

        /// <summary>不支持当前游戏版本。</summary>
        Unsupported,

        /// <summary>解包或生成插件时出错。</summary>
        Failed,

        /// <summary>BepInEx 没有加载它：缺依赖、依赖版本不符，或加载时出错。</summary>
        NotLoaded,

        /// <summary>已加载。</summary>
        Loaded,
    }
}
