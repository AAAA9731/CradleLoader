using CradleLoader.Localization;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Built-in strings of the search bars (<see cref="CLSearchRow"/>, CUI's <see cref="UI.CuiSearchBar"/>); one shared table, only the hints are separate. See <see cref="BuiltinTexts"/> for the pattern.
    /// </summary>
    internal static class SearchStrings
    {
        /// <summary>Label left of the search box.</summary>
        internal const string Label = "&&cl_search_label";

        /// <summary>Hint when the search box is empty (settings UI).</summary>
        internal const string HintSettings = "&&cl_search_hint_settings";

        /// <summary>Hint when the search box is empty (mod manager).</summary>
        internal const string HintMods = "&&cl_search_hint_mods";

        /// <summary>Hint when the search box is empty (CUI search bar without its own hint).</summary>
        internal const string HintGeneric = "&&cl_search_hint_generic";

        /// <summary>Status text when there is a query; <c>{0}</c> is the match count.</summary>
        internal const string Result = "&&cl_search_result";

        /// <summary>Status text when nothing matches.</summary>
        internal const string NoResult = "&&cl_search_no_result";

        /// <summary>Registers this table's strings; called by <see cref="BuiltinTexts.RegisterAll"/>.</summary>
        internal static void Register(LocalizationAPI loc)
        {
            loc.Register(Label, "Search",
                zh: "搜索",
                zhTc: "搜尋",
                ja: "検索");

            // Hints and status texts must fit on one line (about 130px wide), so keep translations short.
            loc.Register(HintSettings, "setting or mod name",
                zh: "设置项或模组名",
                zhTc: "設定或模組名稱",
                ja: "設定名・MOD名");

            loc.Register(HintMods, "mod name or author",
                zh: "模组名或作者",
                zhTc: "模組名或作者",
                ja: "MOD名・作者");

            loc.Register(HintGeneric, "type to filter",
                zh: "输入关键字筛选",
                zhTc: "輸入關鍵字篩選",
                ja: "キーワードで絞り込み");

            loc.Register(Result, "{0} match(es)",
                zh: "命中 {0} 项",
                zhTc: "符合 {0} 項",
                ja: "{0} 件");

            loc.Register(NoResult, "no match",
                zh: "无匹配",
                zhTc: "無符合項目",
                ja: "該当なし");
        }
    }
}
