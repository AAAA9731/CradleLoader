using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 设置项的持久化，后端用 BepInEx 的 <see cref="ConfigFile"/>，每个模组一个文件。值的真身是模组的静态字段，配置条目只是存档：
    /// 启动绑定时文件里的值灌进字段（<see cref="Bind"/>），<c>submitData</c> 时字段写回条目并落盘（<see cref="Commit"/>），
    /// <c>revertData</c> 时字段回到打开设置界面那一刻的快照（<see cref="Revert"/>）。写盘时机全由 <see cref="Commit"/> 决定，所以关闭 <see cref="ConfigFile.SaveOnConfigSet"/>。
    /// </summary>
    internal static class SettingsStore
    {
        /// <summary>配置文件里的节名。一个模组一个文件，不需要再按节细分。</summary>
        const string Section = "Settings";

        static readonly Dictionary<string, ConfigFile> files = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>打开设置界面那一刻的值，用于"取消"回滚。</summary>
        static readonly Dictionary<SettingDefinition, object> snapshot = [];

        /// <summary>
        /// 快照之后是否通过公开的 <c>CLAPI.Settings.Save()</c> 落过盘。落过盘的话，盘上的值已经不是回滚基准，
        /// 玩家取消时要把盘也改回去（见 <see cref="Revert"/>）。
        /// </summary>
        static bool savedSinceSnapshot;

        /// <summary>把一组设置项绑到它的配置文件上，并把文件里存的值灌进模组的静态字段。</summary>
        internal static void Bind(SettingGroup group)
        {
            ConfigFile file;
            try
            {
                file = GetFile(group.ModId);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"[CradleLoader.Settings] Failed to open the config file of {group.ModId}; this group will not be saved: {e}");
                return;
            }

            foreach (SettingDefinition setting in group.Settings)
            {
                // 已绑过的跳过：同一 modId 允许分多次注册。
                if (setting.Entry != null)
                {
                    continue;
                }

                try
                {
                    setting.Entry = setting.BindTo(file, Section);
                    setting.LoadFromConfig();
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError($"[CradleLoader.Settings] Failed to bind {group.ModId}.{setting.Id}; this entry will not be saved: {e}");
                }
            }

            // 绑完立刻写一次盘：SaveOnConfigSet 已关闭，否则玩家没进过设置界面前文件一直是空的。
            try
            {
                file.Save();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"[CradleLoader.Settings] Failed to write out the default config of {group.ModId}: {e}");
            }
        }

        /// <summary>拍一张快照作为回滚基准。在设置界面构造与 resume 时各调一次。</summary>
        internal static void Snapshot()
        {
            snapshot.Clear();
            savedSinceSnapshot = false;
            foreach (SettingDefinition v in CLAPI.Settings.AllSettings)
            {
                snapshot[v] = v.BoxedValue;
            }
        }

        /// <summary>
        /// 字段写回配置条目并落盘。对应原版 <c>UiCFG.submitData</c> 里的 <c>CFG.saveSdFile()</c>。
        /// <paramref name="retakeSnapshot"/> 为真（界面"确定"）时，这次的值成为新的回滚基准；
        /// 为假（公开的 <c>CLAPI.Settings.Save()</c>）时回滚基准不变，因为设置界面可能还开着，玩家随后点"取消"应当回到打开界面时的值。
        /// </summary>
        internal static void Commit(bool retakeSnapshot = true)
        {
            WriteAll();
            if (retakeSnapshot)
            {
                // 提交之后，已落盘的值成为新的回滚基准。
                Snapshot();
            }
            else
            {
                savedSinceSnapshot = true;
            }
        }

        /// <summary>字段写回配置条目，并把每个配置文件落盘。</summary>
        static void WriteAll()
        {
            foreach (SettingDefinition v in CLAPI.Settings.AllSettings)
            {
                try
                {
                    v.SaveToConfig();
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError($"[CradleLoader.Settings] Failed to store {v.RowKey} into its config entry: {e}");
                }
            }

            foreach (KeyValuePair<string, ConfigFile> kv in files)
            {
                try
                {
                    kv.Value.Save();
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError($"[CradleLoader.Settings] Failed to save the config of {kv.Key}: {e}");
                }
            }
        }

        /// <summary>
        /// 字段回滚到快照。对应原版 <c>UiCFG.revertData</c>。
        /// 通常不落盘，磁盘上还是上次提交的内容；但快照之后调过公开的 Save 的话，盘上是没确认的值，这里要把回滚后的值写回去。
        /// </summary>
        internal static void Revert()
        {
            foreach (KeyValuePair<SettingDefinition, object> kv in snapshot)
            {
                // 只回写真正变了的项，避免"进来就取消"触发所有 OnChanged。
                if (!Equals(kv.Key.BoxedValue, kv.Value))
                {
                    kv.Key.Apply(kv.Value, notify: true);
                }
            }

            // 放在循环之后：OnChanged 里也可能调公开的 Save，那时字段还只回滚了一部分，要等全部回滚完再写。
            if (savedSinceSnapshot)
            {
                WriteAll();
                savedSinceSnapshot = false;
            }
        }

        static ConfigFile GetFile(string modId)
        {
            if (files.TryGetValue(modId, out ConfigFile existing))
            {
                return existing;
            }

            Directory.CreateDirectory(CLAPI.Paths.ConfigDir);
            // 创建时不写盘：Bind 绑完会统一 Save 一次。
            var file = new ConfigFile(Path.Combine(CLAPI.Paths.ConfigDir, modId + ".cfg"), saveOnInit: false)
            {
                // 见类注释：写盘时机由 Commit 决定，不能每次赋值都写。
                SaveOnConfigSet = false,
            };
            files[modId] = file;
            return file;
        }
    }
}
