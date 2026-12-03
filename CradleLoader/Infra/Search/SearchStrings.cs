using CradleLoader.Localization;

namespace CradleLoader.Infra
{
    /// <summary>
    /// 搜索栏（<see cref="CLSearchRow"/>、CUI 的 <see cref="UI.CuiSearchBar"/>）的内置文案；共用一张表，仅提示语各用各的。写法见 <see cref="BuiltinTexts"/>。
    /// </summary>
    internal static class SearchStrings
    {
        /// <summary>搜索框左侧的标签。</summary>
        internal const string Label = "&&cl_search_label";

        /// <summary>搜索框为空时的提示语（设置界面用）。</summary>
        internal const string HintSettings = "&&cl_search_hint_settings";

        /// <summary>搜索框为空时的提示语（模组管理页用）。</summary>
        internal const string HintMods = "&&cl_search_hint_mods";

        /// <summary>搜索框为空时的提示语（CUI 搜索栏没指定提示时用）。</summary>
        internal const string HintGeneric = "&&cl_search_hint_generic";

        /// <summary>有查询时的状态文字，<c>{0}</c> 是命中的条数。</summary>
        internal const string Result = "&&cl_search_result";

        /// <summary>一条都没命中时的状态文字。</summary>
        internal const string NoResult = "&&cl_search_no_result";

        /// <summary>登记本表文案，由 <see cref="BuiltinTexts.RegisterAll"/> 调用。</summary>
        internal static void Register(LocalizationAPI loc)
        {
            loc.Register(Label, "Search",
                zh: "搜索",
                zhTc: "搜尋",
                ja: "検索");

            // 提示语与状态文字须压在同一行内（宽度约 130px），译文别写长。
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
