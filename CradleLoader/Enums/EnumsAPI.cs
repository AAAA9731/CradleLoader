using System;
using System.Collections.Generic;

namespace CradleLoader.Enums
{
    /// <summary>
    /// 扩展原版写死的枚举，从 <see cref="CLAPI.Enums"/> 取。用法：
    /// <code>
    /// EnumExtender&lt;UiCFG.CATEG&gt; tabs = CLAPI.Enums.For&lt;UiCFG.CATEG&gt;();
    /// UiCFG.CATEG mine = tabs.Add("mymod", owner: myCategory).Value;   // 8、9 …… 原版名字解析也认得 "mymod"
    /// </code>
    /// 值会写进存档的枚举用区间分配并持久化：
    /// <code>
    /// CLAPI.Enums.For&lt;MGKIND&gt;(EnumAllocation.Range(30000, 40000)).Add("mymod.fire_ball", name: "MYMOD_FIRE_BALL");
    /// </code>
    /// 原版按 <c>_MAX</c> 写死的数组长度、循环上界用 <see cref="EnumTranspilers"/> 换成 <see cref="EnumExtender{TEnum}.Capacity"/>。
    /// </summary>
    public sealed class EnumsAPI
    {
        internal EnumsAPI() { }

        readonly Dictionary<Type, object> extenders = new();

        /// <summary>
        /// 取某个枚举的扩展登记表，第一次取时决定分配方式（缺省 <see cref="EnumAllocation.AfterDefined"/>）。
        /// 之后再传入不同的分配方式会抛异常：同一个枚举的值只能按一种规则分配，否则不同模组会撞值。
        /// </summary>
        public EnumExtender<TEnum> For<TEnum>(EnumAllocation allocation = null) where TEnum : struct, Enum
        {
            if (extenders.TryGetValue(typeof(TEnum), out object existing))
            {
                var extender = (EnumExtender<TEnum>)existing;
                if (allocation != null && !extender.Allocation.SameAs(allocation))
                {
                    throw new InvalidOperationException(
                        $"{typeof(TEnum).FullName} is already extended with allocation \"{extender.Allocation}\"; \"{allocation}\" was requested.");
                }

                return extender;
            }

            allocation ??= EnumAllocation.AfterDefined();
            var created = new EnumExtender<TEnum>(allocation, allocation.Persist ? CLAPI.Paths.StateDir : null);
            extenders[typeof(TEnum)] = created;
            return created;
        }
    }
}
