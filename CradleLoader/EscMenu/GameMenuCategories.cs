using System;
using System.Collections.Generic;
using nel;
using nel.gm;
using XX;
using CradleLoader.Enums;

namespace CradleLoader.EscMenu
{
    /// <summary>Registry of custom categories in the in-game ESC menu. The public entry point is <see cref="CLAPI.Game.Menu.AddCategory"/>.</summary>
    internal static class GameMenuCategories
    {
        /// <summary>Everything registered by one <see cref="Add"/> call.</summary>
        internal sealed class CategoryRegistration
        {
            /// <summary>Raw display name, possibly a localization key starting with <c>&amp;&amp;</c>; evaluated only when the category list is rebuilt.</summary>
            public string DisplayName;
            public Action<UiBoxDesigner> BuildContent;
            public Func<bool> CanEnter;

            /// <summary>Assigned category enum value, fixed at registration.</summary>
            public CATEG Value;
        }

        /// <summary>Number of vanilla category buttons on the left (STAT..CONFIG, CATEG 0..9), used for row height.</summary>
        internal const int VanillaCategoryCount = (int)CATEG._MAX;

        /// <summary>
        /// Extension registry of the menu category enum. Uses the default "after defined values" allocation: vanilla defines up to <c>_MAXGMC</c> (11), so custom categories start at 12
        /// and never overlap sentinels such as <c>_MAX</c> / <c>_ITEMMOVE</c> (10); the vanilla <c>AGmcCache</c>, sized by category value, grows with <see cref="EnumExtender{TEnum}.Capacity"/>.
        /// </summary>
        internal static EnumExtender<CATEG> CategoryValues => CLAPI.Enums.For<CATEG>();

        /// <summary>In left-side display order; enum values do not depend on display position, so inserting in the middle does not change existing categories' values.</summary>
        static readonly List<CategoryRegistration> categories = [];

        /// <summary>Registers a custom category and returns its assigned <c>CATEG</c> integer value; see <see cref="CLAPI.Game.Menu.AddCategory"/> for parameters.</summary>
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

            // Extension registry keys are numbered in registration order and also serve as names for vanilla name lookup. Values are not persisted; keys are only meaningful within this session.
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

        // Above this many categories the row height stops shrinking; a fixed row height with a scroll bar is used instead.
        internal const int ScrollThreshold = 14;

        internal static int TotalCategoryCount => VanillaCategoryCount + categories.Count;

        /// <summary>Replaces the vanilla hard-coded row height divisor for the transpiler; above the threshold the row height is fixed and a scroll bar is used.</summary>
        internal static float CategoryRowDivisor() => Math.Min(TotalCategoryCount, ScrollThreshold);

        internal static bool ShouldScrollCategories => TotalCategoryCount > ScrollThreshold;

        /// <summary><c>BxCategory</c> of the menu that last rebuilt its category list (see Patch_UiGameMenu_remakeLeftCategories).</summary>
        internal static Designer CategoryBox;

        /// <summary>
        /// Replaces <c>getBtn(int)</c> in vanilla UiGameMenu (see Patch_UiGameMenu_CategoryButtonByValue). Vanilla uses the category enum value as the button position:
        /// the two match for vanilla 0..9, but custom category values start at 12 while their button positions start at 10, so lookup by position returns null or another category's button.
        /// On the category list, values 10 and up are looked up by name <c>"categ_" + value</c> (both vanilla and custom buttons are named this way); other boxes and 0..9 use position as in vanilla.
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
