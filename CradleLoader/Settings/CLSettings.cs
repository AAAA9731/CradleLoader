using CradleLoader.DevConsole;
using CradleLoader.Localization;

namespace CradleLoader.Settings
{
    /// <summary>CradleLoader 自己的设置项。</summary>
    [CLSettingGroup("cl", CLStrings.Name, Order = -100, OnLoaded = nameof(ApplyConsole))]
    internal static class CLSettings
    {
        [CLSetting(CLStrings.TitleVersionLine, Description = CLStrings.TitleVersionLineDesc,
            Comment = "在标题画面的游戏版本号下面显示一行 \"摇篮模组 vX.Y.Z\"。")]
        public static bool ShowTitleVersionLine = true;

        [CLSetting(CLStrings.ErrorNotice, Description = CLStrings.ErrorNoticeDesc,
            Comment = "本次运行中出现错误时，回到标题画面列出来。")]
        public static bool ShowErrorNotice = true;

        [CLSetting(CLStrings.BlockVanillaErrorPopup, Description = CLStrings.BlockVanillaErrorPopupDesc,
            Comment = "进标题画面时不弹原版的\"上次运行出过错误\"告知框。")]
        public static bool BlockVanillaErrorPopup = true;

        [CLSetting(CLStrings.ResStrictMode, Description = CLStrings.ResStrictModeDesc,
            Comment = "找不到模组素材时抛异常，而不是记录错误并用占位对象顶替。")]
        public static bool ResStrictMode = false;

        [CLSetting(CLStrings.ResFrameBudget, Min = 0.5, Max = 16, Step = 0.5, Description = CLStrings.ResFrameBudgetDesc,
            Comment = "每帧用在后台加载模组素材（纹理、PXLS 等）上的毫秒数，没做完的留到下一帧。")]
        public static float ResFrameBudgetMilliseconds = 2.0f;

        [CLSetting(CLStrings.DevConsole, Description = CLStrings.DevConsoleDesc, OnChanged = nameof(ApplyConsole),
            Comment = "模组控制台：打开后按热键呼出，输入命令测试模组内容（给物品、开关插件和技能、读写成员……）。")]
        public static bool DevConsole = false;

        [CLSetting(CLStrings.DevConsoleKey, Description = CLStrings.DevConsoleKeyDesc, OnChanged = nameof(ApplyConsole),
            Choices = new[] { "`", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12", "Insert" },
            Comment = "呼出模组控制台的键。")]
        public static ConsoleHotkey DevConsoleKey = ConsoleHotkey.BackQuote;

        [CLSetting(CLStrings.DevConsoleLog, Description = CLStrings.DevConsoleLogDesc, OnChanged = nameof(ApplyConsole),
            Choices = new[] { CLStrings.DevConsoleLogOff, CLStrings.DevConsoleLogErrors, CLStrings.DevConsoleLogWarnings, CLStrings.DevConsoleLogAll },
            Comment = "模组控制台里显示哪些 BepInEx 日志。")]
        public static ConsoleLogLevel DevConsoleLog = ConsoleLogLevel.Warnings;

        private static void ApplyConsole() => ConsoleRuntime.Apply();
    }
}
