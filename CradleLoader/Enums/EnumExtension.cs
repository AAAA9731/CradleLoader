using System;

namespace CradleLoader.Enums
{
    /// <summary>分配出来的一个扩展枚举值。</summary>
    public sealed class EnumExtension<TEnum> where TEnum : struct, Enum
    {
        internal EnumExtension(string key, string name, TEnum value, long number, object owner, int index)
        {
            Key = key;
            Name = name;
            Value = value;
            Number = number;
            Owner = owner;
            Index = index;
        }

        /// <summary>唯一键；持久化的分配以它为准（例如魔法的字符串 Id）。</summary>
        public string Key { get; }

        /// <summary>写进原版名字解析（<c>FEnum&lt;TEnum&gt;</c>）的名字，原版按名字查这个枚举时用它；缺省等于 <see cref="Key"/>。</summary>
        public string Name { get; }

        /// <summary>分配到的枚举值。</summary>
        public TEnum Value { get; }

        /// <summary><see cref="Value"/> 的数值形式。</summary>
        public long Number { get; }

        /// <summary>登记时附带的对象（例如设置分类、菜单分类的注册信息），供按值反查。</summary>
        public object Owner { get; }

        /// <summary>本局登记的先后顺序，从 0 开始。</summary>
        public int Index { get; }

        public override string ToString() => $"{typeof(TEnum).Name}.{Name} = {Number}";
    }
}
