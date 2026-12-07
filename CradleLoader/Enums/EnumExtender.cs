using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using XX;

namespace CradleLoader.Enums
{
    /// <summary>
    /// Registry of extended values for a vanilla enum: allocates values that do not clash with vanilla or other mods, and writes "name ⇄ value" into the game's name lookup.
    /// Obtained from <see cref="EnumsAPI.For{TEnum}(EnumAllocation)"/>; one instance per enum type, shared by all mods so their values never collide.
    /// <para>
    /// The game almost always maps between names and values through <c>XX.FEnum&lt;T&gt;</c>: value → name via the public <c>PreDefineToStr</c>,
    /// name → value via the private cache <c>Ostr</c> (written directly through Krafs.Publicizer, the same way the game writes back to its own cache).
    /// Registering only one side gives "draws fine, does nothing when clicked", so both sides are always written together.
    /// BCL calls such as <c>Enum.ToString()</c> / <c>Enum.Parse</c> do not go through <c>FEnum</c>; extended values stay numbers there.
    /// </para>
    /// </summary>
    public sealed class EnumExtender<TEnum> where TEnum : struct, Enum
    {
        readonly List<EnumExtension<TEnum>> extensions = [];
        readonly Dictionary<string, EnumExtension<TEnum>> byKey = new(StringComparer.Ordinal);
        readonly Dictionary<string, EnumExtension<TEnum>> byName = new(StringComparer.Ordinal);
        readonly Dictionary<long, EnumExtension<TEnum>> byNumber = new();

        /// <summary>"Key → value" pairs read from the persistence file; entries not registered this session are kept so they are not lost on write-back.</summary>
        readonly Dictionary<string, long> persisted = new(StringComparer.Ordinal);

        /// <summary>Next free number for persistent allocation: not below the start and above every recorded value; it only increases.</summary>
        long nextPersisted;

        /// <summary>Cache of <see cref="Capacity"/>: starts at the length vanilla uses for arrays indexed by the enum (highest non-negative defined value + 1) and grows as new values are registered.</summary>
        int capacity;

        readonly long minValue;
        readonly long maxValue;
        readonly long maxDefined;
        readonly string persistPath;

        /// <summary>True when the persistence file exists but cannot be read: allocation is refused so renumbering does not corrupt save contents.</summary>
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
                // The start may be below the highest defined value; defined numbers are skipped by IsTaken.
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

        /// <summary>This enum's allocation mode.</summary>
        internal EnumAllocation Allocation { get; }

        /// <summary>
        /// Whether new values can be allocated. False when the persistence file exists but cannot be read: <see cref="Add"/> then throws,
        /// skipping registration this session rather than renumbering and corrupting save contents.
        /// </summary>
        public bool IsAvailable => brokenReason == null;

        /// <summary>Extended values registered this session, in registration order.</summary>
        public IReadOnlyList<EnumExtension<TEnum>> Extensions => extensions;

        /// <summary>Array length needed to index by enum value: the larger of vanilla's highest non-negative defined value + 1 and the highest allocated value + 1.</summary>
        public int Capacity => capacity;

        /// <summary>
        /// Registers an extended value. Registering the same <paramref name="key"/> again returns the existing one.
        /// </summary>
        /// <param name="key">Unique key; persistent allocation is keyed by it. Must be non-empty and contain no newline or '='.</param>
        /// <param name="owner">Attached object, for reverse lookup by value (<see cref="EnumExtension{TEnum}.Owner"/>).</param>
        /// <param name="name">Name written into the game's name lookup; defaults to <paramref name="key"/>. Must not match a vanilla member name or be purely numeric.</param>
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

        /// <summary>Looks up by key.</summary>
        public bool TryGet(string key, out EnumExtension<TEnum> extension)
        {
            extension = null;
            return key != null && byKey.TryGetValue(key, out extension);
        }

        /// <summary>Looks up by value; returns false for vanilla or unregistered values.</summary>
        public bool TryGet(TEnum value, out EnumExtension<TEnum> extension)
            => byNumber.TryGetValue(ToNumber(value), out extension);

        /// <summary>Looks up the attached object by value; null if the type does not match or the value is not an extended one.</summary>
        public TOwner OwnerOf<TOwner>(TEnum value) where TOwner : class
            => TryGet(value, out EnumExtension<TEnum> extension) ? extension.Owner as TOwner : null;

        /// <summary>Grows an array indexed by enum value to <see cref="Capacity"/>, keeping existing contents.</summary>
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

        // ================== Allocation ==================

        long AllocateNumber(string key)
        {
            if (Allocation.Persist)
            {
                return AllocatePersisted(key);
            }

            // Not persisted: renumbered after the defined values each session, skipping taken ones.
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
        /// Persistent allocation: a key already in the record always keeps its number; if that number is taken by something else, registration is refused.
        /// New keys get the first free number upward from <see cref="nextPersisted"/>.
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
                // If the check itself fails, conservatively treat the value as taken.
                Plugin.Logger.LogWarning($"[CradleLoader.Enums] {typeof(TEnum).FullName}: the occupancy check for {number} threw: {e.Message}");
                return true;
            }
        }

        // ================== Names ==================

        static void BindNames(EnumExtension<TEnum> extension)
        {
            try
            {
                // Value → name.
                FEnum<TEnum>.PreDefineToStr(extension.Value, extension.Name);

                // Name → value: the cache is lazily initialized, so force it to be built before inserting our entry.
                if (FEnum<TEnum>.Ostr == null)
                {
                    FEnum<TEnum>.Init();
                }

                FEnum<TEnum>.Ostr[extension.Name] = extension.Value;
            }
            catch (Exception e)
            {
                CLAPI.Errors.Report(e, $"binding the name '{extension.Name}' of {extension} to the game's name lookup");
            }
        }

        void ValidateName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("The name cannot be empty.", nameof(name));
            }

            // Purely numeric names would be parsed as numbers by Enum.TryParse, confusing name lookup.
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

        // ================== Persistence ==================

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

                // Write a temp file first and then swap it in: if writing crashes halfway, the old file is still intact and no lines are lost.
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

        // ================== Numeric conversion ==================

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
