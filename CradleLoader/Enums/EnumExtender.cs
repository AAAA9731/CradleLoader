using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using XX;

namespace CradleLoader.Enums
{
    /// <summary>
    /// 一个原版枚举的扩展值登记表：分配不与原版和其它模组冲突的值，并把"名字 ⇄ 值"写进原版的名字解析。
    /// 从 <see cref="EnumsAPI.For{TEnum}(EnumAllocation)"/> 取，每个枚举类型全局唯一一份，所有模组共用，彼此不会撞值。
    /// <para>
    /// 原版几乎都经 <c>XX.FEnum&lt;T&gt;</c> 在名字和值之间互查：值 → 名字靠公开的 <c>PreDefineToStr</c>，
    /// 名字 → 值查私有缓存 <c>Ostr</c>（经 Krafs.Publicizer 直接写入，与原版自身回写缓存的方式一致）。
    /// 只登记一半会出现"画得出来、点下去没反应"，所以两边总是一起写。
    /// <c>Enum.ToString()</c> / <c>Enum.Parse</c> 这类 BCL 调用不经过 <c>FEnum</c>，扩展值在那里仍是数字。
    /// </para>
    /// </summary>
    public sealed class EnumExtender<TEnum> where TEnum : struct, Enum
    {
        readonly List<EnumExtension<TEnum>> extensions = [];
        readonly Dictionary<string, EnumExtension<TEnum>> byKey = new(StringComparer.Ordinal);
        readonly Dictionary<string, EnumExtension<TEnum>> byName = new(StringComparer.Ordinal);
        readonly Dictionary<long, EnumExtension<TEnum>> byNumber = new();

        /// <summary>持久化文件里读到的"键 → 值"，本局还没登记的也保留，写回时不丢。</summary>
        readonly Dictionary<string, long> persisted = new(StringComparer.Ordinal);

        /// <summary>
        /// <see cref="persisted"/> 的反向索引：数字 → 占用它的键，供 <see cref="IsReservedForOtherKey"/> 直接查。
        /// 同一个数字被两个键占用只会出现在损坏的持久化文件里，此时记其中一个，见 <see cref="SetPersisted"/>。
        /// </summary>
        readonly Dictionary<long, string> keyByNumber = new();

        /// <summary><see cref="Capacity"/> 的缓存：初值 <see cref="DefinedCapacity"/>，每登记一个新值时取大。</summary>
        int capacity;

        readonly long minValue;
        readonly long maxValue;
        readonly long maxDefined;
        readonly string persistPath;

        /// <summary>持久化文件存在却读不出来时为真：此时拒绝分配，免得重新编号把存档里的内容弄乱。</summary>
        readonly string brokenReason;

        internal EnumExtender(EnumAllocation allocation, string stateDirectory)
        {
            Allocation = allocation;
            (minValue, maxValue) = RangeOf(Enum.GetUnderlyingType(typeof(TEnum)));

            maxDefined = long.MinValue;
            foreach (TEnum value in (TEnum[])Enum.GetValues(typeof(TEnum)))
            {
                maxDefined = Math.Max(maxDefined, ToNumber(value));
            }

            DefinedCapacity = (int)Math.Max(0, Math.Min(int.MaxValue, maxDefined + 1));
            capacity = DefinedCapacity;

            if (allocation.Persist)
            {
                persistPath = Path.Combine(stateDirectory, "enums", typeof(TEnum).FullName + ".txt");
                try
                {
                    Load();
                }
                catch (Exception e)
                {
                    brokenReason = $"the persisted map {persistPath} could not be read: {e.Message}";
                    Plugin.Logger.LogError($"[CradleLoader.Enums] {typeof(TEnum).FullName}: {brokenReason}. No values will be allocated this session.");
                }
            }
        }

        /// <summary>这个枚举的分配方式。</summary>
        public EnumAllocation Allocation { get; }

        /// <summary>
        /// 能否分配新值。持久化文件存在却读不出来时为 false：此时 <see cref="Add"/> 会抛异常，
        /// 宁可本局不注册，也不重新编号把存档里的内容弄乱。
        /// </summary>
        public bool IsAvailable => brokenReason == null;

        /// <summary>本局已登记的扩展值，按登记先后。</summary>
        public IReadOnlyList<EnumExtension<TEnum>> Extensions => extensions;

        /// <summary>原版按枚举值开数组时的长度：最大非负已定义值 + 1（含 <c>_MAX</c> 这类哨兵）。</summary>
        public int DefinedCapacity { get; }

        /// <summary>
        /// 按枚举值开数组所需的长度：原版的 <see cref="DefinedCapacity"/> 与已分配的最大值 + 1 取大者。
        /// 原版写死的 <c>new T[_MAX]</c>、<c>for (i &lt; _MAX)</c> 要换成它，见 <see cref="EnumTranspilers"/>。
        /// 登记新值时同步更新，读取是 O(1)。
        /// </summary>
        public int Capacity => capacity;

        /// <summary>
        /// 登记一个扩展值。同一个 <paramref name="key"/> 重复登记返回已有的那个。
        /// </summary>
        /// <param name="key">唯一键；持久化的分配以它为准，只允许非空且不含换行与 '='。</param>
        /// <param name="owner">附带的对象，供按值反查（<see cref="EnumExtension{TEnum}.Owner"/>）。</param>
        /// <param name="name">写进原版名字解析的名字，缺省用 <paramref name="key"/>；不能与原版成员同名、不能是纯数字。</param>
        public EnumExtension<TEnum> Add(string key, object owner = null, string name = null)
        {
            ValidateKey(key);
            if (byKey.TryGetValue(key, out EnumExtension<TEnum> existing))
            {
                return existing;
            }

            if (brokenReason != null)
            {
                throw new InvalidOperationException($"Cannot extend {typeof(TEnum).FullName}: {brokenReason}.");
            }

            name ??= key;
            ValidateName(name);

            long number = AllocateNumber(key);
            TEnum value = FromNumber(number);
            var extension = new EnumExtension<TEnum>(key, name, value, number, owner, extensions.Count);
            extensions.Add(extension);
            byKey[key] = extension;
            byName[name] = extension;
            byNumber[number] = extension;
            capacity = (int)Math.Min(int.MaxValue, Math.Max(capacity, number + 1));

            BindNames(extension);

            if (Allocation.Persist && (!persisted.TryGetValue(key, out long saved) || saved != number))
            {
                SetPersisted(key, number);
                Save();
            }

            return extension;
        }

        /// <summary>按键查。</summary>
        public bool TryGet(string key, out EnumExtension<TEnum> extension)
        {
            extension = null;
            return key != null && byKey.TryGetValue(key, out extension);
        }

        /// <summary>按值查；原版值或未登记的值返回 false。</summary>
        public bool TryGet(TEnum value, out EnumExtension<TEnum> extension)
            => byNumber.TryGetValue(ToNumber(value), out extension);

        /// <summary>按值查附带的对象，类型不符或不是扩展值时返回 null。</summary>
        public TOwner OwnerOf<TOwner>(TEnum value) where TOwner : class
            => TryGet(value, out EnumExtension<TEnum> extension) ? extension.Owner as TOwner : null;

        /// <summary>是否本局登记的扩展值。</summary>
        public bool IsExtension(TEnum value) => byNumber.ContainsKey(ToNumber(value));

        /// <summary>值的名字：扩展值给登记的名字，原版值给枚举名，都不是时给数字。</summary>
        public string NameOf(TEnum value)
            => TryGet(value, out EnumExtension<TEnum> extension) ? extension.Name : value.ToString();

        /// <summary>把按枚举值索引的数组撑到 <see cref="Capacity"/>，已有内容保留。</summary>
        public void EnsureCapacity<T>(ref T[] array)
        {
            int capacity = Capacity;
            if (array == null)
            {
                array = new T[capacity];
            }
            else if (array.Length < capacity)
            {
                Array.Resize(ref array, capacity);
            }
        }

        // ================== 分配 ==================

        long AllocateNumber(string key)
        {
            if (persisted.TryGetValue(key, out long saved))
            {
                if (InRange(saved) && !IsTaken(saved))
                {
                    return saved;
                }

                Plugin.Logger.LogWarning(
                    $"[CradleLoader.Enums] {typeof(TEnum).FullName}: the persisted value {saved} of '{key}' is now taken or out of range; allocating a new one.");
            }

            long start = Allocation.Start ?? maxDefined + 1;
            long end = Allocation.EndExclusive ?? maxValue + 1;
            start = Math.Max(start, minValue);
            end = Math.Min(end, maxValue + 1);
            for (long candidate = start; candidate < end; candidate++)
            {
                // 持久化表里留给本局没登记的键的值也不能占，否则那个模组下次回来就撞了。
                if (!IsTaken(candidate) && !IsReservedForOtherKey(candidate, key))
                {
                    return candidate;
                }
            }

            throw new InvalidOperationException(
                $"No free value left in {typeof(TEnum).FullName} ({Allocation}).");
        }

        bool InRange(long number)
        {
            long start = Allocation.Start ?? maxDefined + 1;
            long end = Allocation.EndExclusive ?? maxValue + 1;
            return number >= Math.Max(start, minValue) && number < Math.Min(end, maxValue + 1);
        }

        bool IsTaken(long number)
        {
            if (byNumber.ContainsKey(number) || Enum.IsDefined(typeof(TEnum), FromNumber(number)))
            {
                return true;
            }

            try
            {
                return Allocation.IsTaken?.Invoke(number) ?? false;
            }
            catch (Exception e)
            {
                // 判定本身出错时保守地当作已占用。
                Plugin.Logger.LogWarning($"[CradleLoader.Enums] {typeof(TEnum).FullName}: the occupancy check for {number} threw: {e.Message}");
                return true;
            }
        }

        /// <summary>这个数字是否被持久化表里别的键占着（本局未登记的键也算）。</summary>
        bool IsReservedForOtherKey(long number, string key)
            => keyByNumber.TryGetValue(number, out string holder) && holder != key;

        // ================== 名字 ==================

        static void BindNames(EnumExtension<TEnum> extension)
        {
            try
            {
                // 值 → 名字。
                FEnum<TEnum>.PreDefineToStr(extension.Value, extension.Name);

                // 名字 → 值：缓存惰性初始化，先逼它建出来再塞自己那一条。
                if (FEnum<TEnum>.Ostr == null)
                {
                    FEnum<TEnum>.Init();
                }

                FEnum<TEnum>.Ostr[extension.Name] = extension.Value;
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError(
                    $"[CradleLoader.Enums] Could not bind the name '{extension.Name}' of {extension}; the game will not resolve it by name: {e.Message}");
            }
        }

        void ValidateName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("The name cannot be empty.", nameof(name));
            }

            // 纯数字会被 Enum.TryParse 当成数值，与"按名字查"混淆。
            if (long.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            {
                throw new ArgumentException($"The name '{name}' of {typeof(TEnum).FullName} cannot be numeric.", nameof(name));
            }

            if (Enum.IsDefined(typeof(TEnum), name))
            {
                throw new ArgumentException($"'{name}' is already a member of {typeof(TEnum).FullName}.", nameof(name));
            }

            if (byName.ContainsKey(name))
            {
                throw new ArgumentException($"The name '{name}' is already used by another extension of {typeof(TEnum).FullName}.", nameof(name));
            }
        }

        static void ValidateKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.IndexOf('=') >= 0 || key.IndexOf('\n') >= 0 || key.IndexOf('\r') >= 0)
            {
                throw new ArgumentException($"Invalid extension key '{key}': it must be non-empty and contain no '=' or line breaks.", nameof(key));
            }
        }

        // ================== 持久化 ==================

        void Load()
        {
            if (!File.Exists(persistPath))
            {
                return;
            }

            foreach (string raw in File.ReadAllLines(persistPath, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                int separator = line.LastIndexOf('=');
                if (separator <= 0
                    || !long.TryParse(line.Substring(separator + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long number))
                {
                    Plugin.Logger.LogWarning($"[CradleLoader.Enums] Skipping a malformed line in {persistPath}: {line}");
                    continue;
                }

                string key = line.Substring(0, separator).Trim();
                if (persisted.ContainsKey(key))
                {
                    Plugin.Logger.LogWarning($"[CradleLoader.Enums] '{key}' appears twice in {persistPath}; keeping the first.");
                    continue;
                }

                persisted[key] = number;
                keyByNumber.TryAdd(number, key);
            }
        }

        /// <summary>写进持久化表，并同步反向索引。</summary>
        void SetPersisted(string key, long number)
        {
            if (persisted.TryGetValue(key, out long old)
                && keyByNumber.TryGetValue(old, out string holder)
                && holder == key)
            {
                // 旧数字不再归这个键；若别的键也占着它（损坏的文件），改记那个键，免得它的预留丢了。
                keyByNumber.Remove(old);
                foreach (KeyValuePair<string, long> pair in persisted)
                {
                    if (pair.Value == old && pair.Key != key)
                    {
                        keyByNumber[old] = pair.Key;
                        break;
                    }
                }
            }

            persisted[key] = number;
            keyByNumber.TryAdd(number, key);
        }

        void Save()
        {
            try
            {
                var ordered = new List<KeyValuePair<string, long>>(persisted);
                ordered.Sort((left, right) => left.Value.CompareTo(right.Value));

                var text = new StringBuilder();
                text.Append("# CradleLoader: extension key -> numeric value of ").Append(typeof(TEnum).FullName).Append(".\r\n");
                text.Append("# Save files store the numbers, so this map is append-only:\r\n");
                text.Append("# editing or reordering it silently changes what existing saves refer to.\r\n");
                foreach (KeyValuePair<string, long> pair in ordered)
                {
                    text.Append(pair.Key).Append('=').Append(pair.Value.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(persistPath));
                File.WriteAllText(persistPath, text.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"[CradleLoader.Enums] Failed to persist {persistPath}: {e.Message}");
            }
        }

        // ================== 数值换算 ==================

        static long ToNumber(TEnum value) => Convert.ToInt64(value, CultureInfo.InvariantCulture);

        static TEnum FromNumber(long number) => (TEnum)Enum.ToObject(typeof(TEnum), number);

        static (long Min, long Max) RangeOf(Type underlying) => Type.GetTypeCode(underlying) switch
        {
            TypeCode.Byte => (byte.MinValue, byte.MaxValue),
            TypeCode.SByte => (sbyte.MinValue, sbyte.MaxValue),
            TypeCode.Int16 => (short.MinValue, short.MaxValue),
            TypeCode.UInt16 => (ushort.MinValue, ushort.MaxValue),
            TypeCode.Int32 => (int.MinValue, int.MaxValue),
            TypeCode.UInt32 => (uint.MinValue, uint.MaxValue),
            _ => (long.MinValue, long.MaxValue - 1),
        };
    }
}
