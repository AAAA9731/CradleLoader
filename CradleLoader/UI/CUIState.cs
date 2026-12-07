namespace CradleLoader.UI
{
    /// <summary>Lifecycle state of a <see cref="CUIRuntime"/>.</summary>
    public enum CUIState
    {
        /// <summary>Not built yet: no GameObject or UiBoxDesignerFamily.</summary>
        Unbuilt,

        /// <summary>Built and shown.</summary>
        Shown,

        /// <summary>Built and hidden.</summary>
        Hidden,

        /// <summary>Destroyed; no longer usable.</summary>
        Destroyed
    }
}
