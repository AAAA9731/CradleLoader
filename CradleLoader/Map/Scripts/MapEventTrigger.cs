namespace CradleLoader.Map.Scripts
{
    /// <summary>How a map event is triggered, matching the vanilla event type lines <c>load</c>, <c>check</c> and <c>stand</c>.</summary>
    public enum MapEventTrigger
    {
        /// <summary>Runs every time the map is entered (vanilla <c>load</c>). No marker needed.</summary>
        Enter,

        /// <summary>Runs when the inspect key is pressed (vanilla <c>check</c>). Needs a marker.</summary>
        Check,

        /// <summary>Runs when stepping into the marker's area (vanilla <c>stand</c>). Needs a marker.</summary>
        Stand,
    }
}
