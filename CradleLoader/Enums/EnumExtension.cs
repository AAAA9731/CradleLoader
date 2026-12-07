using System;

namespace CradleLoader.Enums
{
    /// <summary>One allocated extended enum value.</summary>
    public sealed class EnumExtension<TEnum> where TEnum : struct, Enum
    {
        internal EnumExtension(string key, string name, TEnum value, long number, object owner)
        {
            Key = key;
            Name = name;
            Value = value;
            Number = number;
            Owner = owner;
        }

        /// <summary>Unique key; persistent allocation is keyed by it (e.g. a magic's string Id).</summary>
        public string Key { get; }

        /// <summary>Name written into the game's name lookup (<c>FEnum&lt;TEnum&gt;</c>), used when vanilla looks up this enum by name; defaults to <see cref="Key"/>.</summary>
        public string Name { get; }

        /// <summary>The allocated enum value.</summary>
        public TEnum Value { get; }

        /// <summary><see cref="Value"/> as a number.</summary>
        internal long Number { get; }

        /// <summary>Object attached at registration (e.g. a menu category's registration info), for reverse lookup by value.</summary>
        public object Owner { get; }

        public override string ToString() => $"{typeof(TEnum).Name}.{Name} = {Number}";
    }
}
