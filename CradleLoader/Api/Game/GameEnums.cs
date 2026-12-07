namespace CradleLoader.API
{
    /// <summary>Notice and safety check mode of the vanilla autosave.</summary>
    public enum GameAutosaveMode
    {
        /// <summary>Normal autosave; keeps the vanilla player-alive and map-ready checks.</summary>
        Normal = 0,

        /// <summary>Bench autosave; same safety checks as normal mode, but with the bench notice style.</summary>
        Bench = 1,

        /// <summary>Forced autosave; skips the vanilla <c>canSave</c> check.</summary>
        Force = 2,
    }

    /// <summary>Actor facing (used by the AI module's public API). The game mostly uses the boolean <c>is_right</c> internally.</summary>
    public enum GameFacing
    {
        /// <summary>Facing left, i.e. vanilla <c>is_right</c> is <c>false</c>.</summary>
        Left = 0,
        /// <summary>Facing right, i.e. vanilla <c>is_right</c> is <c>true</c>.</summary>
        Right = 1,
    }

    /// <summary>Weather kinds, matching <c>WeatherItem.WEATHER</c> value for value (same in 0.29 and 0.30), without referencing the game enum directly.</summary>
    public enum GameWeather
    {
        /// <summary>No special weather; <c>WEATHER.NORMAL</c>.</summary>
        Normal = 0,
        /// <summary>Wind; <c>WEATHER.WIND</c>.</summary>
        Wind = 1,
        /// <summary>Thunder; <c>WEATHER.THUNDER</c>.</summary>
        Thunder = 2,
        /// <summary>Mist; <c>WEATHER.MIST</c>.</summary>
        Mist = 3,
        /// <summary>Drought; <c>WEATHER.DROUGHT</c>.</summary>
        Drought = 4,
        /// <summary>Dense mist; <c>WEATHER.MIST_DENSE</c>.</summary>
        MistDense = 5,
        /// <summary>Plague; <c>WEATHER.PLAGUE</c>.</summary>
        Plague = 6,
    }

    /// <summary>
    /// Game actions, matching the key mapping's action slots (not virtual key codes), so they follow the player's key rebinding.
    /// <c>ButtonZ</c> to <c>ButtonD</c> keep the game's internal slot names; each value's purpose is described using the vanilla key config screen's names (<c>Keyconfig_name_*</c>).
    /// </summary>
    public enum GameInputAction
    {
        /// <summary>Left direction key; <c>KEY.mvLA</c>.</summary>
        Left,
        /// <summary>Right direction key; <c>KEY.mvRA</c>.</summary>
        Right,
        /// <summary>Up direction key; <c>KEY.mvTA</c>.</summary>
        Up,
        /// <summary>Down direction key; <c>KEY.mvBA</c>.</summary>
        Down,
        /// <summary>Jump; <c>KEY.mvJUMP</c>.</summary>
        Jump,
        /// <summary>Run; <c>KEY.mvRUN</c>.</summary>
        Run,
        /// <summary>Check/talk; <c>KEY.mvCHECK</c>.</summary>
        Check,
        /// <summary>Open the game menu; <c>KEY.mvMENU</c>.</summary>
        Menu,
        /// <summary>Submit; <c>KEY.mvSUBMIT</c>.</summary>
        Submit,
        /// <summary>Cancel; <c>KEY.mvCANCEL</c>.</summary>
        Cancel,
        /// <summary>Previous tab; <c>KEY.mvLTAB</c>.</summary>
        TabLeft,
        /// <summary>Next tab; <c>KEY.mvRTAB</c>.</summary>
        TabRight,
        /// <summary>Add item/message log (the vanilla key config name); <c>KEY.mvADD</c>.</summary>
        Add,
        /// <summary>Remove item/hide UI (the vanilla key config name); <c>KEY.mvREM</c>.</summary>
        Remove,
        /// <summary>Attack; <c>KEY.mvZ</c>.</summary>
        ButtonZ,
        /// <summary>Magic; <c>KEY.mvX</c>.</summary>
        ButtonX,
        /// <summary>Switch target; <c>KEY.mvC</c>.</summary>
        ButtonC,
        /// <summary>Map; <c>KEY.mvA</c>.</summary>
        ButtonA,
        /// <summary>Other (the vanilla key config name); <c>KEY.mvS</c>.</summary>
        ButtonS,
        /// <summary>Items; <c>KEY.mvD</c>.</summary>
        ButtonD,
        /// <summary>Evade; <c>KEY.mvLSH</c>.</summary>
        Shift,
    }

    /// <summary>In-game currencies, matching GOLD, CRAFTS and JUICE of <c>CoinStorage.CTYPE</c>. BAR_SCORE, added in 0.30, is not included.</summary>
    public enum GameCurrency
    {
        /// <summary>Gold; <c>CTYPE.GOLD</c>.</summary>
        Gold = 0,
        /// <summary>Materials; <c>CTYPE.CRAFTS</c> (icon <c>money_crafts</c>): earned by selling items at the puppet's roadside stall and spent there.</summary>
        Crafts = 1,
        /// <summary>Essence; <c>CTYPE.JUICE</c> (icon <c>money_juice</c>): earned by selling Noel's juice, milk and eggs in the bar's secret storeroom and spent there.</summary>
        Juice = 2,
    }

    /// <summary>
    /// A plugin's enabled state, and the reason a <c>SetActive</c> was refused.
    /// <see cref="Active"/> and <see cref="Inactive"/> are current states; every other value is a refusal reason.
    /// </summary>
    public enum GameEnhancerActivationStatus
    {
        /// <summary>Obtained, enough slots and allowed by vanilla rules, currently not enabled; can be enabled.</summary>
        Inactive = 0,

        /// <summary>Currently enabled.</summary>
        Active = 1,

        /// <summary>The current save has not obtained this plugin.</summary>
        NotObtained = 2,

        /// <summary>Save or item storage not ready yet (title screen, while loading a save).</summary>
        StorageUnavailable = 3,

        /// <summary>Remaining slots cannot hold this plugin's <c>Cost</c>.</summary>
        NotEnoughSlots = 4,

        /// <summary>Vanilla rules currently forbid changing plugins, e.g. when <c>EnemySummoner.isActiveBorder()</c> is true.</summary>
        RejectedByState = 5,

        /// <summary>The write did not take effect (e.g. the storage needed for the vanilla recalculation is not built yet).</summary>
        Failed = 6,
    }
}
