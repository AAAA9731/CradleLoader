using CradleLoader.Localization;

namespace CradleLoader.Settings
{
    /// <summary>CradleLoader 自己的设置项。</summary>
    [CLSettingGroup("cl", CLStrings.Name, Order = -100)]
    internal static class CLSettings
    {
        [CLSetting(CLStrings.TitleVersionLine, Desc = CLStrings.TitleVersionLineDesc,
            Comment = "在标题画面的游戏版本号下面显示一行 \"摇篮模组 vX.Y.Z\"。")]
        public static bool ShowTitleVersionLine = true;

        [CLSetting(CLStrings.ErrorNotice, Desc = CLStrings.ErrorNoticeDesc,
            Comment = "本次运行中出现错误时，回到标题画面列出来。")]
        public static bool ShowErrorNotice = true;

        [CLSetting(CLStrings.BlockVanillaErrorPopup, Desc = CLStrings.BlockVanillaErrorPopupDesc,
            Comment = "进标题画面时不弹原版的\"上次运行出过错误\"告知框。")]
        public static bool BlockVanillaErrorPopup = true;

        [CLSetting(CLStrings.ResStrictMode, Desc = CLStrings.ResStrictModeDesc,
            Comment = "找不到模组素材时抛异常，而不是记录错误并用占位对象顶替。")]
        public static bool ResStrictMode = false;

        [CLSetting(CLStrings.ResFrameBudget, Min = 0.5, Max = 16, Step = 0.5, Desc = CLStrings.ResFrameBudgetDesc,
            Comment = "每帧用在后台加载模组素材（纹理、PXLS 等）上的毫秒数，没做完的留到下一帧。")]
        public static float ResFrameBudgetMilliseconds = 2.0f;
    }
}
