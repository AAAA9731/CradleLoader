using System;
using System.Collections.Generic;
using nel;
using nel.gm;
using CradleLoader.API;
using CradleLoader.Enums;

namespace CradleLoader.EscMenu
{
    /// <summary>游戏内 ESC 菜单的分类扩展 API，以及菜单打开时是否暂停世界的策略控制。</summary>
    public class GameMenuAPI
    {
        internal GameMenuAPI() { }

        /// <summary>普通 ESC 菜单打开时是否应暂停世界；默认 <c>true</c>，仅在当前进程有效。ESC 补丁不完整时恒为 <c>true</c>（原版行为）。</summary>
        public bool PauseWorldWhileOpen => GameMenuPauseRuntime.PauseWorldWhileOpen;

        /// <summary>设置 ESC 菜单打开时是否暂停世界（默认暂停）。进程级全局状态，不持久化。ESC 补丁不完整时无效（只记一次警告）。</summary>
        public void SetWorldPause(bool enabled) => GameMenuPauseRuntime.SetPolicy(enabled);

        /// <summary>一次 <see cref="AddCategory"/> 注册的完整信息。</summary>
        internal sealed class CategoryRegistration
        {
            public string Name;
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
        readonly List<CategoryRegistration> categories = [];

        /// <summary>在游戏菜单左侧追加一个分类，内容用 <paramref name="buildContent"/> 通过 Designer API 填充。</summary>
        /// <param name="name">分类内部标识，仅作标记，不要求唯一</param>
        /// <param name="displayName">左侧分类按钮显示文案（skin_title，不经本地化表）</param>
        /// <param name="buildContent">分类被打开时如何填充内容区</param>
        /// <param name="canEnter">是否允许进入该分类；返回 false 时表现为原版"锁定"效果</param>
        /// <param name="insertIndex">插入位置（0 为原版分类之后第一个），-1 表示追加到最后</param>
        /// <returns>分配到的 CATEG 整数值（自定义分类从 12 起，注册后不变）</returns>
        /// <exception cref="ArgumentException">插入位置非法时抛出</exception>
        public int AddCategory(string name, string displayName, Action<UiBoxDesigner> buildContent, Func<bool> canEnter = null, int insertIndex = -1)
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

        internal IReadOnlyList<CategoryRegistration> Categories => categories;

        internal bool TryGetCategory(int value, out CategoryRegistration reg)
        {
            reg = CategoryValues.OwnerOf<CategoryRegistration>((CATEG)value);
            return reg != null;
        }

        // 超过此阈值后行高不再压缩，改为固定行高 + 滚动条（视觉判断，不对外暴露）。
        internal const int ScrollThreshold = 14;

        internal static int TotalCategoryCount => VanillaCategoryCount + CLAPI.GameMenu.categories.Count;

        /// <summary>供 transpiler 替换原版硬编码行高除数；超过阈值后固定行高，改用滚动条。</summary>
        public static float CategoryRowDivisor() => Math.Min(TotalCategoryCount, ScrollThreshold);

        internal static bool ShouldScrollCategories => TotalCategoryCount > ScrollThreshold;
    }
}
