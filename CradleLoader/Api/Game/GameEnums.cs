namespace CradleLoader.API
{
    /// <summary>原版自动存档的提示与安全检查模式。</summary>
    public enum GameAutosaveMode
    {
        /// <summary>普通自动存档；沿用原版的玩家存活与地图就绪检查。</summary>
        Normal = 0,

        /// <summary>长椅自动存档；安全检查与普通模式相同，但使用长椅提示样式。</summary>
        Bench = 1,

        /// <summary>强制自动存档；跳过原版的 <c>canSave</c> 检查。</summary>
        Force = 2,
    }

    /// <summary>角色朝向（AI 模块的公开 API 使用）。游戏内部多用布尔 <c>is_right</c> 表示。</summary>
    public enum GameFacing
    {
        Left = 0,
        Right = 1,
    }

    /// <summary>天气种类，与 <c>WeatherItem.WEATHER</c> 逐值对应（0.29 与 0.30 相同），不直接引用游戏枚举。</summary>
    public enum GameWeather
    {
        Normal = 0,
        Wind = 1,
        Thunder = 2,
        Mist = 3,
        Drought = 4,
        MistDense = 5,
        Plague = 6,
    }

    /// <summary>
    /// 游戏动作，对应按键映射的动作槽（不是虚拟键码），因此跟随玩家的改键设置。
    /// <c>ButtonZ</c> 至 <c>ButtonD</c> 沿用游戏内部名字，含义随场景而变。
    /// </summary>
    public enum GameInputAction
    {
        Left,
        Right,
        Up,
        Down,
        Jump,
        Run,
        Check,
        Menu,
        Submit,
        Cancel,
        TabLeft,
        TabRight,
        Add,
        Remove,
        ButtonZ,
        ButtonX,
        ButtonC,
        ButtonA,
        ButtonS,
        ButtonD,
        Shift,
    }

    /// <summary>游戏内的货币，对应 <c>CoinStorage.CTYPE</c> 的 GOLD、CRAFTS、JUICE。0.30 新增的 BAR_SCORE 未列入。</summary>
    public enum GameCurrency
    {
        Gold = 0,
        Crafts = 1,
        Juice = 2,
    }

    /// <summary>
    /// 插件的启用状态，以及一次 <c>SetActive</c> 被拒绝的原因。
    /// <see cref="Active"/> 与 <see cref="Inactive"/> 是当前状态，其余每个值对应一种拒绝原因。
    /// </summary>
    public enum GameEnhancerActivationStatus
    {
        /// <summary>已获得、槽位足够且原版规则允许，当前未启用，可以启用。</summary>
        Inactive = 0,

        /// <summary>当前已启用。</summary>
        Active = 1,

        /// <summary>当前存档还没有获得这个插件。</summary>
        NotObtained = 2,

        /// <summary>存档或物品存储尚未就绪（标题画面、读档中）。</summary>
        StorageUnavailable = 3,

        /// <summary>剩余槽位不足以容纳这个插件的 <c>Cost</c>。</summary>
        NotEnoughSlots = 4,

        /// <summary>原版规则当前禁止改动插件，例如 <c>EnemySummoner.isActiveBorder()</c> 为真时。</summary>
        RejectedByState = 5,

        /// <summary>写入未生效（例如原版重算所需的存储还没建好）。</summary>
        Failed = 6,
    }
}
