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

        /// <summary>持久化分配下一个可用的数：不小于起点，也大于记录里出现过的所有值；只增不减。</summary>
        long nextPersisted;

        /// <summary><see cref="Capacity"/> 的缓存：初值是原版按枚举值开数组时的长度（最大非负已定义值 + 1），每登记一个新值时取大。</summary>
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

            capacity = (int)Math.Max(0, Math.Min(int.MaxValue, maxDefined + 1));

            if (allocation.Persist)
            {
                // 起点可低于已定义的最大值，已定义的数由 IsTaken 跳过。
                nextPersisted = allocation.Start ?? maxDefined + 1;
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
        internal EnumAllocation Allocation { get; }

        /// <summary>
        /// 能否分配新值。持久化文件存在却读不出来时为 false：此时 <see cref="Add"/> 会抛异常，
        /// 宁可本局不注册，也不重新编号把存档里的内容弄乱。
        /// </summary>
        public bool IsAvailable => brokenReason == null;

        /// <summary>本局已登记的扩展值，按登记先后。</summary>
        public IReadOnlyList<EnumExtension<TEnum>> Extensions => extensions;

        /// <summary>按枚举值开数组所需的长度：原版的最大非负已定义值 + 1 与已分配的最大值 + 1 取大者。</summary>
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
            var extension = new EnumExtension<TEnum>(key, name, value, number, owner);
            extensions.Add(extension);
            byKey[key] = extension;
            byName[name] = extension;
            byNumber[number] = extension;
            capacity = (int)Math.Min(int.MaxValue, Math.Max(capacity, number + 1));

            BindNames(extension);

            if (Allocation.Persist && !persisted.ContainsKey(key))
            {
                persisted[key] = number;
                nextPersisted = Math.Max(nextPersisted, number + 1);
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
            if (Allocation.Persist)
            {
                return AllocatePersisted(key);
            }

            // 不持久化：每局从已定义值之后重新排，跳过被占的。
            for (long candidate = maxDefined + 1; candidate <= maxValue; candidate++)
            {
                if (!IsTaken(candidate))
                {
                    return candidate;
                }
            }

            throw new InvalidOperationException($"No free value left in {typeof(TEnum).FullName}.");
        }

        /// <summary>
        /// 持久化分配：记录里有这个键就一直用原来的数，不改号；那个数被别的东西占了就拒绝登记。
        /// 新键从 <see cref="nextPersisted"/> 往上找第一个空着的数。
        /// </summary>
        long AllocatePersisted(string key)
        {
            if (persisted.TryGetValue(key, out long saved))
            {
                if (IsTaken(saved))
                {
                    throw new InvalidOperationException(
                        $"The value {saved} recorded for '{key}' in {typeof(TEnum).FullName} is already taken by something else this session; " +
                        "it is not renumbered, because saves refer to it.");
                }

                return saved;
            }

            long max = Math.Min(Allocation.Max ?? maxValue, maxValue);
            for (long candidate = nextPersisted; candidate <= max; candidate++)
            {
                if (!IsTaken(candidate))
                {
                    return candidate;
                }
            }

            throw new InvalidOperationException($"No free value left in {typeof(TEnum).FullName} ({Allocation}).");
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
                nextPersisted = Math.Max(nextPersisted, number + 1);
            }
        }

        void Save()
        {
            try
            {
                var ordered = new List<KeyValuePair<string, long>>(persisted);
                ordered.Sort((left, right) => left.Value.CompareTo(right.Value));

                var text = new StringBuilder();
                text.Append("# CradleLoader: extension key -> numeric value of ").Append(typeof(TEnum).FullName).Append(".\r\n");
                text.Append("# Save files store the numbers, so this map is append-only: a key keeps its number forever,\r\n");
                text.Append("# new keys only get numbers above every number listed here. Do not edit.\r\n");
                foreach (KeyValuePair<string, long> pair in ordered)
                {
                    text.Append(pair.Key).Append('=').Append(pair.Value.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                }

                // 先写临时文件再换过去：写到一半崩溃时旧文件还完整，不会丢行。
                Directory.CreateDirectory(Path.GetDirectoryName(persistPath));
                string temp = persistPath + ".tmp";
                File.WriteAllText(temp, text.ToString(), new UTF8Encoding(false));
                if (File.Exists(persistPath))
                {
                    File.Replace(temp, persistPath, null);
                }
                else
                {
                    File.Move(temp, persistPath);
                }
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
