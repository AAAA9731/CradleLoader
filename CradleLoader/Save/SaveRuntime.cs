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
    /// [CLSaveData] 的登记表和这一局的实例。读档、保存、新游戏由 Patch 下的三个补丁在主线程驱动。
    /// 读不出来的数据恢复成初始值并提示玩家，不阻止原版存档。
    /// </summary>
    internal static class SaveRuntime
    {
        sealed class Partition
        {
            internal Type Type;
            internal string Id;
            internal ushort Version;
            /// <summary>提示里显示的模组名。</summary>
            internal string Owner;
            internal object Current;

            /// <summary>
            /// 读档时读不出来（版本比这份代码新、OnLoaded 抛异常）的原始记录。数据本身没坏，只是这份代码读不了，
            /// 所以存档时如果本局没改过，要写回原始记录，不能用初始值把它盖掉；模组装回来或修好之后还能读。CRC 坏的不记。
            /// </summary>
            internal SavePartitionRecord Unreadable;

            /// <summary>读档失败那一刻初始值序列化后的字节，用来判断本局有没有改过；为 null 表示没法比较。</summary>
            internal byte[] UnreadableInitial;
        }

        static readonly Dictionary<Type, Partition> byType = new Dictionary<Type, Partition>();
        static readonly SortedDictionary<string, Partition> byId = new SortedDictionary<string, Partition>(StringComparer.Ordinal);

        /// <summary>存档里有、本次没有登记的分区（模组没装）：原样写回，模组装回来数据还在。</summary>
        static readonly List<SavePartitionRecord> unknown = new List<SavePartitionRecord>();

        /// <summary>这次读档被重置的模组，世界开始后提示一次。</summary>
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

        /// <summary>由 <c>Plugin.Start</c> 最先调用：此时所有插件都已 Awake，模块初始化还没开始。</summary>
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

        /// <summary>新游戏。原版在读档前、读档失败后也会调 <c>COOK.newGame</c>，所以这里也是读档的起点。</summary>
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
        /// 从一份存档读回模组数据：先全部重置为初始值，再逐个分区读回。
        /// 读不了的分区保持初始值并记下来；没安装的模组的分区原样留着，下次存档时写回。
        /// </summary>
        /// <param name="data">存档全部字节，可以比 <paramref name="length"/> 长。</param>
        /// <param name="length">有效字节数。</param>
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

                    // 校验和坏的数据本身就不完整，照旧丢弃；其余的数据是完好的，只是这份代码读不了，记下来。
                    if (!record.PayloadDamaged)
                    {
                        partition.Unreadable = record;
                        partition.UnreadableInitial = TrySerialize(partition);
                    }
                }
            }
        }

        /// <summary>生成追加到原版存档末尾的容器。某个分区写不出来时跳过它并提示，其余照常保存。</summary>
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

                    // 当前值写不出来时，读不出来的原始记录也不能丢：照旧提示，但把原件留在存档里。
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
        /// 读不出来的分区在本局没改过（当前值序列化后和读档时的初始值字节一样）就写回原始记录。
        /// 初始值没法序列化时无从比较，同样保留原始记录：宁可这局的改动不落盘，也不把还能救回来的数据盖掉。
        /// </summary>
        static bool KeepsUnreadable(Partition partition, byte[] payload) =>
            partition.Unreadable != null
            && (partition.UnreadableInitial == null || payload.SequenceEqual(partition.UnreadableInitial));

        /// <summary>序列化当前值（读档失败时它还是初始值）；失败返回 <c>null</c>。</summary>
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

        /// <summary>反序列化一个分区，成功后才替换实例；返回失败原因，成功时为 <c>null</c>。</summary>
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

        /// <summary>返回不合格的原因，合格时为 <c>null</c>。</summary>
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

            // 同一个 ID 先登记的生效；后来的若能顶掉前面的，数据归谁就取决于插件加载顺序。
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

        // 读档时 UI 可能还没建好：等世界开始，再排到下一帧显示。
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

        /// <summary>用原版的提示条（<c>UILog</c>）显示；没有 UI 时只有日志。</summary>
        static void Alert(string text, IEnumerable<string> owners)
        {
            string names = string.Join(", ", owners.Distinct());
            UILog.Instance?.AddAlert(string.Format(CLAPI.Localization.Text(text), names), UILogRow.TYPE.ALERT);
        }
    }
}
