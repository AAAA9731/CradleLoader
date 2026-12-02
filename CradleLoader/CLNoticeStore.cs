using System;
using System.IO;
using BepInEx.Configuration;

namespace CradleLoader
{
    /// <summary>
    /// <c>_cl_notice.cfg</c> 的唯一 <see cref="ConfigFile"/> 实例，供 <see cref="CLModWarning"/> 与
    /// <see cref="CLErrorNotice"/> 共用；必须共享同一实例，否则后保存的会把先保存的值覆盖回旧值。
    /// </summary>
    internal static class CLNoticeStore
    {
        const string FileName = "_cl_notice.cfg";

        static ConfigFile file;
        static bool resolved;

        /// <summary>打不开时为 null；调用方按"存不了就不存，不影响本局"处理。</summary>
        internal static ConfigFile File
        {
            get
            {
                if (resolved)
                {
                    return file;
                }

                resolved = true;

                try
                {
                    Directory.CreateDirectory(CLAPI.Paths.ConfigDir);
                    file = new ConfigFile(Path.Combine(CLAPI.Paths.ConfigDir, FileName), saveOnInit: true);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError($"[CradleLoader] Failed to open {FileName}; the state of the title-screen notice pages cannot be saved: {e}");
                    file = null;
                }

                return file;
            }
        }
    }
}
