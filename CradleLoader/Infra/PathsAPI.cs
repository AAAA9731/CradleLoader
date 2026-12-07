using System;
using System.IO;
using System.Reflection;
using BepInEx;
using CradleLoader.Loader;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Infra
{
    /// <summary>CradleLoader's folder layout, from <see cref="CLAPI.Paths"/>; public for mod authors so they do not build paths themselves.</summary>
    public sealed class PathsAPI
    {
        internal PathsAPI() { }

        /// <summary>CradleLoader's own install folder: <c>plugins/CradleLoader/</c>.</summary>
        public string CLRoot => Path.Combine(Paths.PluginPath, "CradleLoader");

        /// <summary>Settings config folder: <c>BepInEx/config/CradleLoader/</c>; under config because it is user data, kept apart from plugins.</summary>
        public string ConfigDir => Path.Combine(Paths.ConfigPath, "CradleLoader");

        /// <summary>CradleLoader's runtime output and state folder: <c>BepInEx/CradleLoader/</c>; separate from plugins (replaced as a whole) and config (backed up separately).</summary>
        public string StateDir => ModLayout.StateDir;

        /// <summary>Mod package folder: <c>game folder/Mods/</c>, holding <c>.cmod</c> files or folders with the same layout.</summary>
        public string ModsDir => ModLayout.ModsDir;

        /// <summary>
        /// Root of plugins generated for mod packages: <c>BepInEx/plugins/CradleLoader.Mods/</c>, one subfolder named by Id per package (the package's dlls and the generated plugin dll).
        /// Managed by the preloader: on startup anything not belonging to an installed mod package is deleted, so do not put anything else in it.
        /// </summary>
        public string ModPluginsDir => ModLayout.ModPluginsDir;

        /// <summary>
        /// Root of mod package content: <c>BepInEx/CradleLoader/content/</c>, containing <c>&lt;module&gt;/&lt;mod Id&gt;/</c> (e.g. <c>Res/someone.hatmod/</c>).
        /// Managed by the preloader, so do not put anything else in it either; deleting it entirely is fine, the next launch installs it again.
        /// </summary>
        public string ContentDir => ModLayout.ContentDir;

        /// <summary>
        /// Default resource root of a mod. For assemblies in a mod package it is the package's resource folder <c>content/Res/&lt;Id&gt;/</c> (the package's <c>Res/</c>);
        /// for ordinary BepInEx plugins it is the subfolder next to the dll named like the dll (without extension), e.g.
        /// <c>plugins/WNMN/WeNeedMoreNoels.dll</c> → <c>plugins/WNMN/WeNeedMoreNoels/</c>.
        /// </summary>
        public string DefaultResRootOf(Assembly assembly)
        {
            if (assembly == null)
            {
                throw new ArgumentNullException(nameof(assembly));
            }

            ModPackage package = ModPackageRegistry.Of(assembly);
            if (package?.ResDirectory != null)
            {
                return package.ResDirectory;
            }

            string location = assembly.Location;
            string directory = Path.GetDirectoryName(location);
            string name = Path.GetFileNameWithoutExtension(location);
            return Path.Combine(string.IsNullOrEmpty(directory) ? "." : directory, name);
        }

        /// <summary>Creates each folder idempotently; called once as early as possible by <see cref="Plugin"/> in Awake.</summary>
        internal void EnsureDirectories()
        {
            Directory.CreateDirectory(ConfigDir);
            Directory.CreateDirectory(StateDir);
            Directory.CreateDirectory(ModsDir);
        }
    }
}
