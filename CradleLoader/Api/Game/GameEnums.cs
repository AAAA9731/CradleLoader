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

    /// <summary>角色朝向（AI 模块的公开 API 用它）。游戏内部用布尔 <c>is_right</c>/<c>XX.AIM</c> 表示，这里改用具名类型以避免调用点含义不明。</summary>
    public enum GameFacing
    {
        Left = 0,
        Right = 1,
    }

    /// <summary>天气种类，与游戏的 <c>WeatherItem.WEATHER</c> 一一对应但独立定义，避免跟随游戏枚举变动漂移。</summary>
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
    /// 游戏动作，对应内部按键映射的动作槽而非虚拟键码，天然跟随玩家改键设置。
    /// <c>ButtonZ</c>–<c>ButtonD</c> 保留游戏内部字母命名，因为其含义随场景变化，不适合起具体名字。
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

    /// <summary>游戏里的几种货币。与 <c>CoinStorage.CTYPE</c> 一一对应。</summary>
    public enum GameCurrency
    {
        Gold = 0,
        Crafts = 1,
        Juice = 2,
    }

    /// <summary>
    /// 查询"这个游戏内插件现在能不能启用"，以及一次 <c>SetActive</c> 的确定结果。
    /// 每个值只表示一种原因，不把"查询状态"和"操作失败"混在同一个值里：
    /// <see cref="Active"/>/<see cref="Inactive"/> 描述当前状态，其余描述一次拒绝的具体原因。
    /// </summary>
    public enum GameEnhancerActivationStatus
    {
        /// <summary>已获得、槽位足够、原版规则允许，当前处于<b>未启用</b>状态，可以启用。</summary>
        Inactive = 0,

        /// <summary>当前已经启用。</summary>
        Active = 1,

        /// <summary>当前存档还没有获得这个插件。</summary>
        NotObtained = 2,

        /// <summary>存档或物品存储尚未就绪（还在标题画面、读档中）。</summary>
        StorageUnavailable = 3,

        /// <summary>剩余槽位不足以容纳这个插件的 <c>Cost</c>。</summary>
        NotEnoughSlots = 4,

        /// <summary>原版规则当前禁止改动插件（例如 <c>EnemySummoner.isActiveBorder()</c> 期间）。</summary>
        RejectedByState = 5,

        /// <summary>写入未生效（例如原版重算所需的存储还没建好）。</summary>
        Failed = 6,
    }
}
