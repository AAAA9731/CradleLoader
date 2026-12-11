using CradleLoader.DevConsole;
using CradleLoader.Localization;

namespace CradleLoader.Settings
{
    /// <summary>CradleLoader's own settings.</summary>
    [CLSettingGroup("cl", CLStrings.Name, Order = -100, OnLoaded = nameof(ApplyConsole))]
    internal static class CLSettings
    {
        [CLSetting(CLStrings.TitleVersionLine, Description = CLStrings.TitleVersionLineDesc,
            Comment = "Show a \"CradleLoader vX.Y.Z\" line below the game version on the title screen.")]
        public static bool ShowTitleVersionLine = true;

        [CLSetting(CLStrings.ErrorNotice, Description = CLStrings.ErrorNoticeDesc,
            Comment = "When errors occur during this run, list them on returning to the title screen.")]
        public static bool ShowErrorNotice = true;

        [CLSetting(CLStrings.UpdateCheck, Description = CLStrings.UpdateCheckDesc,
            Comment = "At startup, ask cradleofstella.com for the latest CradleLoader version and show a notice on the title screen when a newer one is out.")]
        public static bool CheckForUpdates = true;

        [CLSetting(CLStrings.BlockVanillaErrorPopup, Description = CLStrings.BlockVanillaErrorPopupDesc,
            Comment = "Do not show the game's \"errors occurred last run\" notice on entering the title screen.")]
        public static bool BlockVanillaErrorPopup = true;

        [CLSetting(CLStrings.ResStrictMode, Description = CLStrings.ResStrictModeDesc,
            Comment = "Throw when a mod resource is not found, instead of logging an error and substituting a placeholder.")]
        public static bool ResStrictMode = false;

        [CLSetting(CLStrings.ResFrameBudget, Min = 0.5, Max = 16, Step = 0.5, Description = CLStrings.ResFrameBudgetDesc,
            Comment = "Milliseconds per frame spent loading mod resources (textures, PXLS, etc.) in the background; unfinished work continues next frame.")]
        public static float ResFrameBudgetMilliseconds = 2.0f;

        [CLSetting(CLStrings.DevConsole, Description = CLStrings.DevConsoleDesc, OnChanged = nameof(ApplyConsole),
            Comment = "Mod console: when on, open it with the hotkey and enter commands to test mod content (give items, toggle plugins and skills, read and write members...).")]
        public static bool DevConsole = false;

        [CLSetting(CLStrings.DevConsoleKey, Description = CLStrings.DevConsoleKeyDesc, OnChanged = nameof(ApplyConsole),
            Choices = new[] { "`", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12", "Insert" },
            Comment = "Key that opens the mod console.")]
        public static ConsoleHotkey DevConsoleKey = ConsoleHotkey.BackQuote;

        [CLSetting(CLStrings.DevConsoleLog, Description = CLStrings.DevConsoleLogDesc, OnChanged = nameof(ApplyConsole),
            Choices = new[] { CLStrings.DevConsoleLogOff, CLStrings.DevConsoleLogErrors, CLStrings.DevConsoleLogWarnings, CLStrings.DevConsoleLogAll },
            Comment = "Which BepInEx log messages the mod console shows.")]
        public static ConsoleLogLevel DevConsoleLog = ConsoleLogLevel.Warnings;

        private static void ApplyConsole() => ConsoleRuntime.Apply();
    }
}
