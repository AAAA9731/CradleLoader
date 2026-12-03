using CradleLoader.Localization;

namespace CradleLoader.Settings
{
    /// <summary>
    /// CradleLoader 自己暴露给玩家的设置项，刻意收得很紧，只放玩家真会想改的显示偏好。
    /// </summary>
    [CLSettingGroup("cl", CLStrings.Name, Order = -100)]
    internal static class CLSettings
    {
        [CLSetting(CLStrings.TitleVersionLine, Desc = CLStrings.TitleVersionLineDesc)]
        public static bool ShowTitleVersionLine = true;

        [CLSetting(CLStrings.ErrorNotice, Desc = CLStrings.ErrorNoticeDesc)]
        public static bool ShowErrorNotice = true;

        [CLSetting(CLStrings.BlockVanillaErrorPopup, Desc = CLStrings.BlockVanillaErrorPopupDesc)]
        public static bool BlockVanillaErrorPopup = true;
    }
}
