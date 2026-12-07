namespace CradleLoader.UI
{
    /// <summary>Entry point of the CUI module.</summary>
    public static class UIAPI
    {
        /// <summary>CUIs shared by name: registration, lookup and display control.</summary>
        public static CuiRegistry Cui { get; } = new();

        /// <summary>Connects CUIs to title screen buttons: a click opens, the cancel key closes, and the bottom button bar follows.</summary>
        public static MainMenuCuiFacade MainMenu { get; } = new();

        /// <summary>Connects CUI content to the category content area of the in-game ESC menu.</summary>
        public static GameMenuCuiFacade GameMenu { get; } = new();
    }
}
