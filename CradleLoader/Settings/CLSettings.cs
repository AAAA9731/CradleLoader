using CradleLoader.Localization;

namespace CradleLoader.Settings
{
    /// <summary>
    /// CradleLoader 自己暴露给玩家的设置项，刻意收得很紧，只放玩家真会想改的显示偏好。
    /// 排障用的旋钮在 <see cref="Diagnostics.DiagnosticsConfig"/> 里单独管理（看门狗须在 <c>Awake</c> 前带阈值起跑，等不到这里的特性扫描）。
    /// </summary>
    [CLSettingGroup("cl", "CradleLoader", Order = -100)]
    internal static class CLSettings
    {
        [CLSetting(CLStrings.TitleVersionLine, Desc = CLStrings.TitleVersionLineDesc)]
        public static bool ShowTitleVersionLine = true;

        [CLSetting(CLStrings.ErrorNotice, Desc = CLStrings.ErrorNoticeDesc)]
        public static bool ShowErrorNotice = true;
    }
}
