using CradleLoader.Localization;

namespace CradleLoader.Settings
{
    /// <summary>
    /// CradleLoader 自己暴露给玩家的设置项，刻意收得很紧，只放玩家真会想改的显示偏好。
    /// </summary>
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
    }
}
