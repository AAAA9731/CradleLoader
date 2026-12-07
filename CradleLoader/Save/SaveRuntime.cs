using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using nel;
using CradleLoader.API;
using CradleLoader.Save.Format;

namespace CradleLoader.Save
{
    /// <summary>
    /// Registry of [CLSaveData] and this run's instances. Loading, saving and new game are driven on the main thread by the three patches under Patch.
    /// Data that cannot be read is reset to its initial value with a notice to the player, without blocking the vanilla save.
    /// </summary>
    internal static class SaveRuntime
    {
        sealed class Partition
        {
            internal Type Type;
            internal string Id;
            internal ushort Version;
            /// <summary>Mod name shown in notices.</summary>
            internal string Owner;
            internal object Current;

            /// <summary>
            /// Raw records that could not be read on load (version newer than this code, OnLoaded threw). The data itself is fine; this code just cannot read it,
            /// so if this run has not changed it, the raw record is written back on save instead of being overwritten with the initial value; it can still be read once the mod is reinstalled or fixed. Records with bad CRCs are not kept.
            /// </summary>
            internal SavePartitionRecord Unreadable;

            /// <summary>Bytes of the serialized initial value at the moment loading failed, used to tell whether this run changed it; null means it cannot be compared.</summary>
            internal byte[] UnreadableInitial;
        }

        static readonly Dictionary<Type, Partition> byType = new Dictionary<Type, Partition>();
        static readonly SortedDictionary<string, Partition> byId = new SortedDictionary<string, Partition>(StringComparer.Ordinal);

        /// <summary>Partitions in the save that are not registered this time (mod not installed): written back as is, so the data is still there when the mod comes back.</summary>
        static readonly List<SavePartitionRecord> unknown = new List<SavePartitionRecord>();

        /// <summary>Mods reset by this load; a notice is shown once after the world starts.</summary>
        static readonly List<string> resetOwners = new List<string>();

        static bool scanned;

        internal static T Get<T>() where T : class
        {
            if (byType.TryGetValue(typeof(T), out Partition partition))
            {
                return (T)partition.Current;
            }

            throw new InvalidOperationException(scanned
                ? $"{typeof(T).FullName} is not registered save data. Mark it [CLSaveData]; if it is marked, the log says why it was rejected."
                : "Save data is not available yet: [CLSaveData] classes are registered after all plugins have loaded.");
        }

        /// <summary>Called first by <c>Plugin.Start</c>: all plugins have run Awake, module initialization has not started.</summary>
        internal static void ScanAll()
        {
            foreach ((Type type, CLSaveDataAttribute attr) in CLAPI.Types.InPluginsWith<CLSaveDataAttribute>())
            {
                string error = Validate(type, attr);
                if (error != null)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader] [CLSaveData] {type.FullName} skipped: {error}");
                    continue;
                }

                var partition = new Partition
                {
                    Type = type,
                    Id = attr.Id,
                    Version = (ushort)attr.Version,
                    Owner = Loader.ModulesAPI.ModNameOf(type.Assembly) ?? attr.Id,
                };

                try
                {
                    partition.Current = Create(type);
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader] [CLSaveData] {type.FullName} skipped: its constructor threw: {ex.InnerException?.Message ?? ex.Message}");
                    continue;
                }

                byType.Add(type, partition);
                byId.Add(partition.Id, partition);
            }

            scanned = true;
            CLAPI.Game.Callbacks.WorldStarted += OnWorldStarted;

            if (byId.Count > 0)
            {
                Plugin.Logger.LogMessage($"[CradleLoader] Registered {byId.Count} [CLSaveData] classes.");
            }
        }

        /// <summary>New game. The game also calls <c>COOK.newGame</c> before loading and after a failed load, so this is also where loading starts.</summary>
        internal static void ResetForNewGame()
        {
            foreach (Partition partition in byId.Values)
            {
                partition.Unreadable = null;
                partition.UnreadableInitial = null;
                try
                {
                    partition.Current = Create(partition.Type);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"creating the initial save data {partition.Id}");
                }
            }

            unknown.Clear();
            resetOwners.Clear();
        }

        /// <summary>
        /// Reads mod data back from a save: first resets everything to initial values, then reads back partition by partition.
        /// Partitions that cannot be read keep their initial values and are recorded; partitions of mods not installed are kept as is and written back on the next save.
        /// </summary>
        /// <param name="data">All bytes of the save; may be longer than <paramref name="length"/>.</param>
        /// <param name="length">Number of valid bytes.</param>
        internal static void Load(byte[] data, int length)
        {
            ResetForNewGame();

            SaveContainerReadResult result = SaveContainerReader.Read(data, length);
            switch (result.Status)
            {
                case SaveContainerStatus.Absent:
                    return;

                case SaveContainerStatus.Corrupt:
                case SaveContainerStatus.UnsupportedFormat:
                    Plugin.Logger.LogWarning($"[CradleLoader] Mod save data in this save is unreadable, all of it was reset: {result.Message}");
                    resetOwners.AddRange(byId.Values.Select(p => p.Owner));
                    return;
            }

            foreach (SavePartitionRecord record in result.Partitions)
            {
                if (!byId.TryGetValue(record.Id, out Partition partition))
                {
                    if (record.PayloadDamaged)
                    {
                        Plugin.Logger.LogWarning($"[CradleLoader] Dropped the damaged save data {record.Id} of a mod that is not installed.");
                    }
                    else
                    {
                        unknown.Add(record);
                    }

                    continue;
                }

                string error = record.PayloadDamaged ? "checksum mismatch"
                    : record.SchemaVersion > partition.Version ? $"saved as version {record.SchemaVersion}, newer than {partition.Version}"
                    : Read(partition, record);

                if (error != null)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader] Save data {partition.Id} ({partition.Owner}) was reset to its initial value: {error}");
                    resetOwners.Add(partition.Owner);

                    // Data with a bad checksum is incomplete in itself and is dropped as before; other data is intact but unreadable by this code, so it is recorded.
                    if (!record.PayloadDamaged)
                    {
                        partition.Unreadable = record;
                        partition.UnreadableInitial = TrySerialize(partition);
                    }
                }
            }
        }

        /// <summary>Builds the container appended to the end of the vanilla save. A partition that cannot be written is skipped with a notice; the rest save as usual.</summary>
        internal static byte[] BuildContainer()
        {
            var records = new List<SavePartitionRecord>(byId.Count + unknown.Count);
            var failed = new List<string>();
            foreach (Partition partition in byId.Values)
            {
                try
                {
                    byte[] payload = SaveJson.Serialize(partition.Current, partition.Type);
                    if (payload.Length > SaveFormatLimits.MaxPartitionPayload)
                    {
                        throw new InvalidDataException($"{payload.Length} bytes, over the {SaveFormatLimits.MaxPartitionPayload}-byte limit");
                    }

                    records.Add(KeepsUnreadable(partition, payload)
                        ? partition.Unreadable
                        : new SavePartitionRecord(partition.Id, partition.Version, 0, payload));
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogWarning($"[CradleLoader] Save data {partition.Id} ({partition.Owner}) was not saved: {ex.Message}");
                    failed.Add(partition.Owner);

                    // When the current value cannot be written, the unreadable raw record must not be lost either: show the notice as usual but keep the original in the save.
                    if (partition.Unreadable != null)
                    {
                        records.Add(partition.Unreadable);
                    }
                }
            }

            records.AddRange(unknown);
            records.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));

            if (failed.Count > 0)
            {
                Alert(SaveStrings.WriteFailed, failed);
            }

            return SaveContainerWriter.Write(records);
        }

        /// <summary>
        /// Partitions that could not be read are written back as raw records if this run did not change them (the serialized current value equals the initial value bytes at load time).
        /// When the initial value cannot be serialized there is nothing to compare, so the raw record is kept too: better to lose this run's changes than overwrite data that can still be recovered.
        /// </summary>
        static bool KeepsUnreadable(Partition partition, byte[] payload) =>
            partition.Unreadable != null
            && (partition.UnreadableInitial == null || payload.SequenceEqual(partition.UnreadableInitial));

        /// <summary>Serializes the current value (still the initial value when loading failed); returns <c>null</c> on failure.</summary>
        static byte[] TrySerialize(Partition partition)
        {
            try
            {
                return SaveJson.Serialize(partition.Current, partition.Type);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Save data {partition.Id} ({partition.Owner}) has no serializable initial value: {ex.Message}");
                return null;
            }
        }

        /// <summary>Deserializes one partition and replaces the instance only on success; returns the failure reason, or <c>null</c> on success.</summary>
        static string Read(Partition partition, SavePartitionRecord record)
        {
            try
            {
                object value = SaveJson.Deserialize(record.Payload, partition.Type)
                    ?? throw new InvalidDataException("the stored value is null");
                (value as ICLSaveDataLoaded)?.OnLoaded(record.SchemaVersion);
                partition.Current = value;
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        static object Create(Type type) => Activator.CreateInstance(type);

        /// <summary>Returns the reason the type is invalid, or <c>null</c> when valid.</summary>
        static string Validate(Type type, CLSaveDataAttribute attr)
        {
            if (!type.IsClass || type.IsAbstract || type.ContainsGenericParameters)
            {
                return "it must be a non-abstract, non-generic class";
            }

            if (type.GetConstructor(Type.EmptyTypes) == null)
            {
                return "it needs a public parameterless constructor";
            }

            if (attr.Version < 1 || attr.Version > ushort.MaxValue)
            {
                return $"Version {attr.Version} is outside 1..{ushort.MaxValue}";
            }

            string idError = ValidateId(attr.Id);
            if (idError != null)
            {
                return idError;
            }

            // The first registration of an ID wins; if later ones could replace it, who owns the data would depend on plugin load order.
            return byId.TryGetValue(attr.Id, out Partition other)
                ? $"id \"{attr.Id}\" is already used by {other.Type.FullName}"
                : null;
        }

        static string ValidateId(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return "the id is empty";
            }

            if (Encoding.UTF8.GetByteCount(id) > SaveFormatLimits.MaxIdBytes)
            {
                return $"id \"{id}\" is longer than {SaveFormatLimits.MaxIdBytes} bytes";
            }

            if (id[0] == '/' || id[id.Length - 1] == '/' || id.Contains("//"))
            {
                return $"id \"{id}\" must not start or end with '/' or contain \"//\"";
            }

            foreach (char c in id)
            {
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '-' || c == '_' || c == '/'))
                {
                    return $"id \"{id}\" contains '{c}'; only ASCII letters, digits and . - _ / are allowed";
                }
            }

            return null;
        }

        // The UI may not be built yet during loading: wait for the world to start, then show it on the next frame.
        static void OnWorldStarted(object sender, WorldStartedEventArgs e)
        {
            if (resetOwners.Count == 0)
            {
                return;
            }

            string[] owners = resetOwners.ToArray();
            resetOwners.Clear();
            Infra.CallbackRuntime.Enqueue(() => Alert(SaveStrings.Reset, owners));
        }

        /// <summary>Shown with the game's notice bar (<c>UILog</c>); only logged when there is no UI.</summary>
        static void Alert(string text, IEnumerable<string> owners)
        {
            string names = string.Join(", ", owners.Distinct());
            UILog.Instance?.AddAlert(string.Format(CLAPI.Localization.Text(text), names), UILogRow.TYPE.ALERT);
        }
    }
}
