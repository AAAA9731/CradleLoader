using System;
using System.Collections.Generic;
using nel;
using nel.gm;
using XX;
using CradleLoader.Enums;

namespace CradleLoader.EscMenu
{
    /// <summary>游戏内 ESC 菜单的自定义分类登记表。公开入口是 <see cref="CLAPI.Game.Menu.AddCategory"/>。</summary>
    internal static class GameMenuCategories
    {
        /// <summary>一次 <see cref="Add"/> 注册的完整信息。</summary>
        internal sealed class CategoryRegistration
        {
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
        internal static int Add(string displayName, Action<UiBoxDesigner> buildContent, Func<bool> canEnter, int insertIndex)
        {
            var registration = new CategoryRegistration
            {
                DisplayName = displayName,
                BuildContent = buildContent ?? throw new ArgumentNullException(nameof(buildContent)),
                CanEnter = canEnter ?? (() => true),
            };

            if (insertIndex != -1 && (insertIndex < 0 || insertIndex > categories.Count))
            {
                throw new ArgumentException("Illegal category insert position", nameof(insertIndex));
            }

            // 扩展登记表的键按登记先后编号，同时用作原版名字解析的名字。值不持久化，键只在本局内有意义。
            string key = "CL_GM_" + CategoryValues.Extensions.Count;
            registration.Value = CategoryValues.Add(key, registration).Value;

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

        // 分类超过这个数后不再压缩行高，改成固定行高加滚动条。
        internal const int ScrollThreshold = 14;

        internal static int TotalCategoryCount => VanillaCategoryCount + categories.Count;

        /// <summary>供 transpiler 替换原版硬编码行高除数；超过阈值后固定行高，改用滚动条。</summary>
        internal static float CategoryRowDivisor() => Math.Min(TotalCategoryCount, ScrollThreshold);

        internal static bool ShouldScrollCategories => TotalCategoryCount > ScrollThreshold;

        /// <summary>最近一次重建分类列表的那个菜单的 <c>BxCategory</c>（见 Patch_UiGameMenu_remakeLeftCategories）。</summary>
        internal static Designer CategoryBox;

        /// <summary>
        /// 代替原版 UiGameMenu 里的 <c>getBtn(int)</c>（见 Patch_UiGameMenu_CategoryButtonByValue）。原版拿分类枚举值当按钮位置用：
        /// 原版 0..9 两者一样，自定义分类的值从 12 起、按钮位置却从 10 起，按位置取到的是 null 或别的分类的按钮。
        /// 分类列表上 10 及以上的值改按名字 <c>"categ_" + 值</c> 取（原版和自定义按钮都这样命名）；别的盒子、0..9 照原版按位置取。
        /// </summary>
        internal static aBtn ButtonAt(Designer box, int index)
        {
            if (index >= VanillaCategoryCount && box != null && ReferenceEquals(box, CategoryBox))
            {
                return box.getBtn("categ_" + index);
            }

            return box.getBtn(index);
        }
    }
}
