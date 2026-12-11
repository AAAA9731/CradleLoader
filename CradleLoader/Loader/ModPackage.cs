using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Loader
{
    /// <summary>
    /// A mod package: a <c>.cmod</c> file under <c>Mods/</c> in the game folder, or a folder with the same layout (for development).
    /// Information comes from <c>About/About.xml</c> in the package; disabled packages, packages with an invalid manifest and packages that failed to load also have an entry. Get it from <see cref="ModulesAPI.Packages"/>.
    /// Packages are installed by the preloader before BepInEx scans plugins: code goes into <see cref="PluginDirectory"/>, resources and data into each module's content folder.
    /// </summary>
    public sealed class ModPackage
    {
        internal ModPackage() { }

        /// <summary>Unique identifier, also the GUID of the BepInEx plugin generated for this package. null when About.xml cannot be read.</summary>
        public string Id { get; internal set; }

        /// <summary>Display name; the file name without extension when About.xml cannot be read.</summary>
        public string Name { get; internal set; }

        /// <summary>Version (<c>x.y.z</c>); null when About.xml cannot be read.</summary>
        public string Version { get; internal set; }

        /// <summary>Author; null if not filled in.</summary>
        public string Author { get; internal set; }

        /// <summary>Description; null if not filled in.</summary>
        public string Description { get; internal set; }

        /// <summary>Homepage or release page URL; null if not filled in.</summary>
        public string Url { get; internal set; }

        /// <summary>
        /// Game version the package is made for (full version, e.g. <c>0.30i</c>); null means any. A package targets only one game version;
        /// packages for other game versions are ignored during the scan and do not appear in the list.
        /// </summary>
        public string GameVersion { get; internal set; }

        /// <summary>Packages or BepInEx plugins it depends on.</summary>
        public IReadOnlyList<ModDependency> Dependencies { get; internal set; } = [];

        /// <summary>Full path of the package in <c>Mods/</c> (a <c>.cmod</c> file or a folder); has a <c>.disabled</c> suffix when disabled.</summary>
        public string SourcePath { get; internal set; }

        /// <summary>Whether it is a folder package.</summary>
        public bool IsFolder { get; internal set; }

        /// <summary>Opaque source fingerprint recorded by the preloader for this installation. Available for archives and folder packages. Null when no fingerprint was recorded.</summary>
        public string InstallFingerprint { get; internal set; }

        /// <summary>Whether the package is enabled, i.e. its name has no <c>.disabled</c> suffix. Changes take effect after restarting the game.</summary>
        public bool Enabled { get; internal set; }

        /// <summary>Load state in this launch.</summary>
        public ModPackageState State { get; internal set; }

        /// <summary>Why it did not load (one English sentence); null when fine. Also set when a disabled package has an invalid manifest, but that does not count as a load failure.</summary>
        public string Problem { get; internal set; }

        /// <summary>
        /// This package's plugin folder <c>BepInEx/plugins/CradleLoader.Mods/&lt;Id&gt;/</c>: the DLLs from the package's <c>Assemblies/</c> plus the generated plugin DLL (<c>cmod.&lt;Id&gt;.dll</c>).
        /// null when the package is not installed (disabled, invalid manifest, failed to load).
        /// </summary>
        public string PluginDirectory { get; internal set; }

        /// <summary>Resource folder <c>BepInEx/CradleLoader/content/Res/&lt;Id&gt;/</c> that the package's <c>Res/</c> is installed to; null when the package is not installed. The folder does not exist when the package has no <c>Res/</c>.</summary>
        public string ResDirectory => DataDirectoryOf(ModLayout.ResFolder);

        /// <summary>Plugin BepInEx loaded for this package; null if not loaded.</summary>
        public PluginInfo Plugin { get; internal set; }

        /// <summary>Assemblies loaded from the package's <c>Assemblies/</c> (only after BepInEx has loaded the package); empty if not loaded.</summary>
        public IReadOnlyList<Assembly> Assemblies { get; internal set; } = [];

        /// <summary>Category of the reason it did not load; the load failure notice uses it for a localized one-liner.</summary>
        internal ModProblemKind ProblemKind { get; set; }

        /// <summary>Object involved in the reason (dependency Id, name of the clashing plugin, etc.); null if none.</summary>
        internal string ProblemSubject { get; set; }

        /// <summary>Full paths of the DLLs in the plugin folder that belong to this package (excluding the generated plugin).</summary>
        internal IReadOnlyList<string> AssemblyFiles { get; set; } = [];

        /// <summary>
        /// Folder <c>BepInEx/CradleLoader/content/&lt;module&gt;/&lt;Id&gt;/</c> that the package's <c>Data/&lt;module&gt;/</c> is installed to, read by each module itself;
        /// null when the package is not installed. The folder does not exist when the package has no data for that module.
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

    /// <summary>A dependency declared in About.xml.</summary>
    public sealed class ModDependency
    {
        internal ModDependency(string id, string versionRange)
        {
            Id = id;
            VersionRange = versionRange;
        }

        /// <summary>Package Id of the dependency, or the GUID of a plain BepInEx plugin.</summary>
        public string Id { get; }

        /// <summary>Version range (such as <c>&gt;=1.0.0</c>); null means any version.</summary>
        public string VersionRange { get; }
    }

    /// <summary>State of a mod package in this launch.</summary>
    public enum ModPackageState
    {
        /// <summary>Installed by the preloader and waiting for BepInEx to load it (also the state during the package's own Awake).</summary>
        Pending,

        /// <summary>The name has <c>.disabled</c>; not loaded.</summary>
        Disabled,

        /// <summary>About.xml is missing or invalid, or the Id clashes with a loaded BepInEx plugin.</summary>
        Invalid,

        /// <summary>On a dependency cycle, or unpacking or generating the plugin failed.</summary>
        Failed,

        /// <summary>BepInEx did not load it: a missing dependency, a dependency version mismatch, or an error while loading.</summary>
        NotLoaded,

        /// <summary>Loaded.</summary>
        Loaded,
    }
}
