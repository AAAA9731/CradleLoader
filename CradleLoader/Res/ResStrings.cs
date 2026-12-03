using CradleLoader.Localization;

namespace CradleLoader.Res
{
    /// <summary>资源子系统设置项的内置文案。写法见 <see cref="BuiltinTexts"/>。</summary>
    internal static class ResStrings
    {
        internal const string Group = "&&cl_res_settings_group";
        internal const string StrictMode = "&&cl_res_settings_strict";
        internal const string StrictModeDesc = "&&cl_res_settings_strict_desc";
        internal const string FrameBudget = "&&cl_res_settings_frame_budget";
        internal const string FrameBudgetDesc = "&&cl_res_settings_frame_budget_desc";

        /// <summary>登记本表文案，由 <see cref="BuiltinTexts.RegisterAll"/> 调用。</summary>
        internal static void Register(LocalizationAPI loc)
        {
            loc.Register(Group, "Resources",
                zh: "资源库",
                zhTc: "資源庫",
                ja: "リソース");

            loc.Register(StrictMode, "Strict mode",
                zh: "严格模式",
                zhTc: "嚴格模式",
                ja: "厳格モード");

            loc.Register(StrictModeDesc,
                "Throw an exception when an asset is missing, instead of logging an error and "
                + "using a placeholder.\nFor mod authors — leave it off while playing.",
                zh: "找不到资源时抛异常，而不是记录错误并用占位对象顶替。\n"
                    + "这是给模组作者用的，平时玩请保持关闭。",
                zhTc: "找不到資源時擲回例外，而不是記錄錯誤並以預留位置物件替代。\n"
                    + "這是給模組作者用的，平時遊玩請保持關閉。",
                ja: "リソースが見つからないとき、エラー記録と代替表示ではなく例外を投げます。\n"
                    + "MOD制作者向けです。通常プレイではオフのままに。");

            loc.Register(FrameBudget, "Loading budget per frame (ms)",
                zh: "每帧加载预算（毫秒）",
                zhTc: "每幀載入預算（毫秒）",
                ja: "1フレームあたりの読み込み時間（ミリ秒）");

            loc.Register(FrameBudgetDesc,
                "Time spent each frame on background loading (textures, PXLS, …); the rest "
                + "continues next frame.\nHigher loads mod assets sooner but makes the frame "
                + "rate less even.",
                zh: "每帧用在后台加载（纹理、PXLS 等）上的时间，没做完的留到下一帧。\n"
                    + "调大加载更快，但帧率没那么平稳。",
                zhTc: "每幀用於背景載入（材質、PXLS 等）的時間，沒做完的留到下一幀。\n"
                    + "調高會載入得更快，但幀率較不穩定。",
                ja: "テクスチャやPXLSなどの読み込みに1フレームで使う時間です。残りは次のフレームへ。\n"
                    + "大きくすると読み込みは早くなりますが、フレームレートは不安定になります。");
        }
    }
}
