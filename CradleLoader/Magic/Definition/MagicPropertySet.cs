using System;
using System.Collections;
using System.Collections.Generic;
using CradleLoader.Magic.Authoring;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>一条自定义静态属性的运行时快照。值在注册期就已定型，施法期只读。</summary>
    public readonly struct MagicPropertyEntry
    {
        internal MagicPropertyEntry(string name, MagicPropertyType type, object value)
        {
            Name = name;
            Type = type;
            Value = value;
        }

        public string Name { get; }

        public MagicPropertyType Type { get; }

        /// <summary>装箱后的值：<see cref="int"/>、<see cref="float"/>、<see cref="bool"/> 或 <see cref="string"/>。</summary>
        public object Value { get; }
    }

    /// <summary>
    /// 自定义静态属性表，按 <c>.cmagic</c> 的行顺序排列。生成代码另外为每条属性提供强类型的
    /// <c>public static</c> 只读属性，作者应直接用那些属性；这张表用于按名字查看参数。
    /// </summary>
    public sealed class MagicPropertySet : IReadOnlyList<MagicPropertyEntry>
    {
        /// <summary>空表单例，没有自定义属性的魔法共用它。</summary>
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

        public int Count => entries.Count;

        /// <summary>按声明顺序取；顺序与 <c>.cmagic</c> 里的行顺序一致。</summary>
        public MagicPropertyEntry this[int i] => entries[i];

        /// <summary>按名字取一条属性，找不到或 name 为 null 时返回 false。</summary>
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

        public IEnumerator<MagicPropertyEntry> GetEnumerator() => entries.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
