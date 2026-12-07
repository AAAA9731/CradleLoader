using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;

namespace CradleLoader.Settings
{
    /// <summary>
    /// Persistence of settings, backed by BepInEx's <see cref="ConfigFile"/>, one file per mod. The real value is the mod's static field; the config entry is only storage:
    /// at startup binding the file's value is loaded into the field (<see cref="Bind"/>); on <c>submitData</c> the field is written to the entry and saved (<see cref="Commit"/>);
    /// on <c>revertData</c> the field returns to the snapshot taken when the settings screen opened (<see cref="Revert"/>). <see cref="Commit"/> alone decides when to write, so <see cref="ConfigFile.SaveOnConfigSet"/> is turned off.
    /// </summary>
    internal static class SettingsStore
    {
        /// <summary>Section name in the config file. One file per mod, so no further sections are needed.</summary>
        const string Section = "Settings";

        static readonly Dictionary<string, ConfigFile> files = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Values at the moment the settings screen opened, for "Cancel" rollback.</summary>
        static readonly Dictionary<SettingDefinition, object> snapshot = [];

        /// <summary>
        /// Whether it was saved through the public <c>CLAPI.Settings.Save()</c> since the snapshot. If so, the values on disk are no longer the rollback baseline,
        /// and cancelling must revert the disk too (see <see cref="Revert"/>).
        /// </summary>
        static bool savedSinceSnapshot;

        /// <summary>Binds a group of settings to its config file and loads the saved values into the mod's static fields.</summary>
        internal static void Bind(SettingGroup group)
        {
            ConfigFile file;
            try
            {
                file = GetFile(group.ModId);
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, $"opening the config file of {group.ModId} (this group will not be saved)");
                return;
            }

            foreach (SettingDefinition setting in group.Settings)
            {
                // Skip already-bound ones: the same modId may register in several passes.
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
                    CLAPI.Errors.Report(e, $"binding the setting {group.ModId}.{setting.Id} (this entry will not be saved)");
                }
            }

            // Save once right after binding: SaveOnConfigSet is off, otherwise the file would stay empty until the player opens the settings screen.
            try
            {
                file.Save();
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, $"writing out the default config of {group.ModId}");
            }
        }

        /// <summary>Takes a snapshot as the rollback baseline. Called once when the settings screen is constructed and once on resume.</summary>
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
        /// Writes fields back to config entries and saves. Corresponds to <c>CFG.saveSdFile()</c> in the game's <c>UiCFG.submitData</c>.
        /// When <paramref name="retakeSnapshot"/> is true (the screen's "OK"), these values become the new rollback baseline;
        /// when false (the public <c>CLAPI.Settings.Save()</c>), the baseline stays, because the settings screen may still be open and a later "Cancel" should return to the values from when it opened.
        /// </summary>
        internal static void Commit(bool retakeSnapshot = true)
        {
            WriteAll();
            if (retakeSnapshot)
            {
                // After submitting, the saved values become the new rollback baseline.
                Snapshot();
            }
            else
            {
                savedSinceSnapshot = true;
            }
        }

        /// <summary>Writes fields back to config entries and saves each config file.</summary>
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
                    CLAPI.Errors.Report(e, $"storing {v.RowKey} into its config entry");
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
                    CLAPI.Errors.Report(e, $"saving the config of {kv.Key}");
                }
            }
        }

        /// <summary>
        /// Rolls fields back to the snapshot. Corresponds to the game's <c>UiCFG.revertData</c>.
        /// Usually nothing is saved, since disk still holds the last submit; but if the public Save was called after the snapshot, disk holds unconfirmed values and the rolled-back values must be written back.
        /// </summary>
        internal static void Revert()
        {
            foreach (KeyValuePair<SettingDefinition, object> kv in snapshot)
            {
                // Only write back items that really changed, so "open then cancel" does not fire every OnChanged.
                if (!Equals(kv.Key.BoxedValue, kv.Value))
                {
                    kv.Key.Apply(kv.Value, notify: true);
                }
            }

            // After the loop: OnChanged may also call the public Save while fields are only partly rolled back, so write once everything is rolled back.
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
            // Do not save on creation: Bind saves once after binding everything.
            var file = new ConfigFile(Path.Combine(CLAPI.Paths.ConfigDir, modId + ".cfg"), saveOnInit: false)
            {
                // See the class comment: Commit decides when to save; it must not save on every assignment.
                SaveOnConfigSet = false,
            };
            files[modId] = file;
            return file;
        }
    }
}
