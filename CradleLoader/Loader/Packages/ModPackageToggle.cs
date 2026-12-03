using System;
using System.IO;

namespace CradleLoader.Loader.Packages
{
    /// <summary>启用、禁用模组包：给 <c>Mods/</c> 里的包改名（加上或去掉 <c>.disabled</c>）。下次启动时预加载器按新名字装或撤。</summary>
    internal static class ModPackageToggle
    {
        /// <summary>改名切换启停，下次启动生效。失败时返回 false 并给出原因，不抛异常。</summary>
        internal static bool SetEnabled(ModPackage package, bool enabled, out string error)
        {
            if (package.Enabled == enabled)
            {
                error = null;
                return true;
            }

            string from = package.SourcePath;
            string to = enabled ? ModLayout.StripSuffix(from, ModLayout.DisabledSuffix) : from + ModLayout.DisabledSuffix;
            if (File.Exists(to) || Directory.Exists(to))
            {
                error = $"\"{Path.GetFileName(to)}\" already exists.";
                return false;
            }

            try
            {
                if (package.IsFolder)
                {
                    Directory.Move(from, to);
                }
                else
                {
                    File.Move(from, to);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Plugin.Logger.LogWarning($"[CradleLoader] Failed to toggle mod package \"{Path.GetFileName(from)}\": {ex.Message}");
                return false;
            }

            package.SourcePath = to;
            package.Enabled = enabled;
            error = null;
            return true;
        }
    }
}
