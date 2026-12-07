using CradleLoader.Title;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        /// <summary>Main menu button API.</summary>
        public static MainMenuAPI MainMenu { get; } = new();

        /// <summary>Settings API: declared settings are rendered into the game's settings UI and saved automatically.</summary>
        public static Settings.SettingsAPI Settings { get; } = new();

        // The game capability entry point CLAPI.Game is a nested static class defined in Api/Game/CLGameAPI.cs; custom ESC menu categories are there too (CLAPI.Game.Menu.AddCategory).

        /// <summary>Evaluates display strings (<c>&amp;&amp;key</c>); key lookup checks the game's text table first, then CradleLoader's string table (built-in strings and <c>.clang</c>).</summary>
        public static Localization.LocalizationAPI Localization { get; } = new();

        /// <summary>
        /// Mod save data: classes marked with <see cref="Save.CLSaveDataAttribute"/> are saved and loaded with the vanilla save, written after the vanilla data in <c>.aicsave</c>.
        /// Requesting a vanilla autosave is a separate entry point, <see cref="Game.Save"/>.
        /// </summary>
        public static Save.SaveAPI Save { get; } = new();

        /// <summary>Mod resources: mounted per mod folder, giving images, audio, video, PXLS and more; <see cref="Res.CLResourceAttribute"/> can also fill fields automatically at startup.</summary>
        public static Res.ResAPI Res { get; } = new();

        /// <summary>Event commands: adds commands to the game's event scripts, see <see cref="Events.EventAPI"/>; mods can also register by marking methods with <c>[CLEventCommand]</c>.</summary>
        public static Events.EventAPI Events { get; } = new();

        /// <summary>Custom crafting recipes: look up recipe keys, check whether one is learned, and teach the player a recipe. Recipes themselves are defined in .cct; see <see cref="Crafting.CraftingAPI"/>.</summary>
        public static Crafting.CraftingAPI Crafting { get; } = new();

        // -- Shared infrastructure below.

        /// <summary>Read-only view of plugins BepInEx has loaded; soft dependency checks go through <see cref="Loader.ModulesAPI.IsLoaded"/>.</summary>
        public static Loader.ModulesAPI Modules { get; } = new();

        /// <summary>Folder layout of the CradleLoader family. See <see cref="Infra.PathsAPI"/>.</summary>
        public static Infra.PathsAPI Paths { get; } = new();

        /// <summary>Type scanning: results cached per assembly; types that fail to load in an assembly are skipped. See <see cref="Infra.TypesAPI"/>.</summary>
        public static Infra.TypesAPI Types { get; } = new();

        /// <summary>Extends enums hardcoded in the game: assigns non-clashing enum values to mod content and makes the game's name parsing recognize them. See <see cref="Enums.EnumsAPI"/>.</summary>
        public static Enums.EnumsAPI Enums { get; } = new();

        /// <summary>Error reporting: writes to the log and tells the player on the title screen. See <see cref="Errors.ErrorsAPI"/>.</summary>
        public static Errors.ErrorsAPI Errors { get; } = new();

        /// <summary>In-game mod console (opened with a hotkey once enabled in settings): print and run commands; add commands with <see cref="DevConsole.CLCommandAttribute"/>.</summary>
        public static DevConsole.DevConsoleAPI DevConsole { get; } = new();
    }
}
