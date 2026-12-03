using System;
using System.Collections.Generic;
using nel;
using nel.gm;
using CradleLoader.Enums;

namespace CradleLoader.EscMenu
{
    /// <summary>游戏内 ESC 菜单的自定义分类登记表。公开入口是 <see cref="CLAPI.Game.Menu.AddCategory"/>。</summary>
    internal static class GameMenuCategories
    {
        /// <summary>一次 <see cref="Add"/> 注册的完整信息。</summary>
        internal sealed class CategoryRegistration
        {
            public string Name;
            /// <summary>显示名的原始串，可能是 <c>&amp;&amp;</c> 开头的本地化键；重建分类列表时才求值。</summary>
            public string DisplayName;
            public Action<UiBoxDesigner> BuildContent;
            public Func<bool> CanEnter;

            /// <summary>分配到的分类枚举值，注册时定下、之后不变。</summary>
            public CATEG Value;
        }

        /// <summary>原版左侧的分类按钮数（STAT..CONFIG，CATEG 的 0..9），用于行高计算。</summary>
        internal const int VanillaCategoryCount = (int)CATEG._MAX;

        /// <summary>
        /// 菜单分类枚举的扩展登记表。分配方式取缺省的"已定义值之后"：原版定义到 <c>_MAXGMC</c>（11），自定义分类从 12 起，
        /// 不会与 <c>_MAX</c> / <c>_ITEMMOVE</c>（10）这类哨兵值重合；原版按分类值开的 <c>AGmcCache</c> 随 <see cref="EnumExtender{TEnum}.Capacity"/> 扩容。
        /// </summary>
        internal static EnumExtender<CATEG> CategoryValues => CLAPI.Enums.For<CATEG>();

        /// <summary>按左侧显示顺序排列；枚举值与显示位置无关，插入中间不会让已有分类改值。</summary>
        static readonly List<CategoryRegistration> categories = [];

        /// <summary>登记一个自定义分类并返回分配到的 <c>CATEG</c> 整数值，参数语义见 <see cref="CLAPI.Game.Menu.AddCategory"/>。</summary>
        internal static int Add(string name, string displayName, Action<UiBoxDesigner> buildContent, Func<bool> canEnter, int insertIndex)
        {
            var registration = new CategoryRegistration
            {
                Name = name,
                DisplayName = displayName,
                BuildContent = buildContent ?? throw new ArgumentNullException(nameof(buildContent)),
                CanEnter = canEnter ?? (() => true),
            };

            if (insertIndex != -1 && (insertIndex < 0 || insertIndex > categories.Count))
            {
                throw new ArgumentException("Illegal category insert position", nameof(insertIndex));
            }

            // name 不要求唯一，扩展登记表的键要唯一：重名时补序号。值不持久化，键只在本局内有意义。
            string key = string.IsNullOrEmpty(name) ? "category" : name;
            for (int suffix = 2; CategoryValues.TryGet(key, out _); suffix++)
            {
                key = (string.IsNullOrEmpty(name) ? "category" : name) + "#" + suffix;
            }

            registration.Value = CategoryValues.Add(key, registration, "CL_GM_" + CategoryValues.Extensions.Count).Value;

            if (insertIndex == -1)
            {
                categories.Add(registration);
            }
            else
            {
                categories.Insert(insertIndex, registration);
            }

            return (int)registration.Value;
        }

        internal static IReadOnlyList<CategoryRegistration> Categories => categories;

        internal static bool TryGetCategory(int value, out CategoryRegistration reg)
        {
            reg = CategoryValues.OwnerOf<CategoryRegistration>((CATEG)value);
            return reg != null;
        }

        // 超过此阈值后行高不再压缩，改为固定行高 + 滚动条（视觉判断，不对外暴露）。
        internal const int ScrollThreshold = 14;

        internal static int TotalCategoryCount => VanillaCategoryCount + categories.Count;

        /// <summary>供 transpiler 替换原版硬编码行高除数；超过阈值后固定行高，改用滚动条。</summary>
        internal static float CategoryRowDivisor() => Math.Min(TotalCategoryCount, ScrollThreshold);

        internal static bool ShouldScrollCategories => TotalCategoryCount > ScrollThreshold;
    }
}
