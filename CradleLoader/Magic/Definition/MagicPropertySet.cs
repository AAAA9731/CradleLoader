using System;
using System.Collections;
using System.Collections.Generic;
using CradleLoader.Magic.Authoring;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>Runtime snapshot of one custom static property. Values are fixed at registration and read-only while casting.</summary>
    public readonly struct MagicPropertyEntry
    {
        internal MagicPropertyEntry(string name, MagicPropertyType type, object value)
        {
            Name = name;
            Type = type;
            Value = value;
        }

        /// <summary>Property name, as written in <c>.cmagic</c>; a valid C# identifier, unique within one magic, case-sensitive.</summary>
        public string Name { get; }

        /// <summary>The property's value type, which decides what kind of value <see cref="Value"/> holds.</summary>
        public MagicPropertyType Type { get; }

        /// <summary>The boxed value: <see cref="int"/>, <see cref="float"/>, <see cref="bool"/> or <see cref="string"/>.</summary>
        public object Value { get; }
    }

    /// <summary>
    /// Custom static property table, in <c>.cmagic</c> row order. Generated code also provides a strongly typed
    /// <c>public static</c> read-only property per entry, which authors should use directly; this table is for looking up parameters by name.
    /// </summary>
    public sealed class MagicPropertySet : IReadOnlyList<MagicPropertyEntry>
    {
        /// <summary>Shared empty table, used by all magic without custom properties.</summary>
        public static readonly MagicPropertySet Empty = new MagicPropertySet(new List<MagicPropertyEntry>());

        private readonly List<MagicPropertyEntry> entries;
        private readonly Dictionary<string, int> index;

        internal MagicPropertySet(List<MagicPropertyEntry> entries)
        {
            this.entries = entries;
            index = new Dictionary<string, int>(entries.Count, StringComparer.Ordinal);
            for (int i = 0; i < entries.Count; i++)
            {
                index[entries[i].Name] = i;
            }
        }

        /// <summary>Number of custom properties; 0 when there are none.</summary>
        public int Count => entries.Count;

        /// <summary>Gets by declaration order, which matches the row order in <c>.cmagic</c>.</summary>
        public MagicPropertyEntry this[int i] => entries[i];

        /// <summary>Gets a property by name; returns false if not found or name is null.</summary>
        public bool TryGet(string name, out MagicPropertyEntry entry)
        {
            if (name != null && index.TryGetValue(name, out int i))
            {
                entry = entries[i];
                return true;
            }

            entry = default;
            return false;
        }

        /// <summary>Enumerates entries in <c>.cmagic</c> row order.</summary>
        public IEnumerator<MagicPropertyEntry> GetEnumerator() => entries.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
