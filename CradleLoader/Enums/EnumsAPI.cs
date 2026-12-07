using System;
using System.Collections.Generic;

namespace CradleLoader.Enums
{
    /// <summary>
    /// Extends enums hard-coded in the game, from <see cref="CLAPI.Enums"/>. Usage (this is how ESC menu categories are extended):
    /// <code>
    /// EnumExtender&lt;nel.gm.CATEG&gt; categories = CLAPI.Enums.For&lt;nel.gm.CATEG&gt;();
    /// nel.gm.CATEG mine = categories.Add("mymod", owner: myCategory).Value;   // 12, 13 ... the game's name lookup also recognizes "mymod"
    /// </code>
    /// Enums whose values are written to saves use range allocation with persistence:
    /// <code>
    /// CLAPI.Enums.For&lt;MGKIND&gt;(EnumAllocation.Persistent(30000)).Add("mymod.fire_ball", name: "MYMOD_FIRE_BALL");
    /// </code>
    /// Arrays vanilla indexes by enum value are grown with <see cref="EnumExtender{TEnum}.EnsureCapacity{T}"/>.
    /// </summary>
    public sealed class EnumsAPI
    {
        internal EnumsAPI() { }

        readonly Dictionary<Type, object> extenders = new();

        /// <summary>
        /// Gets the extension registry of an enum; the first call decides the allocation mode (default <see cref="EnumAllocation.AfterDefined"/>).
        /// Passing a different mode later throws: one enum's values can follow only one rule, or different mods would collide.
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
