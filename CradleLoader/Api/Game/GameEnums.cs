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
        /// <summary>朝左，即原版 <c>is_right</c> 为 <c>false</c>。</summary>
        Left = 0,
        /// <summary>朝右，即原版 <c>is_right</c> 为 <c>true</c>。</summary>
        Right = 1,
    }

    /// <summary>天气种类，与 <c>WeatherItem.WEATHER</c> 逐值对应（0.29 与 0.30 相同），不直接引用游戏枚举。</summary>
    public enum GameWeather
    {
        /// <summary>无特殊天气，对应 <c>WEATHER.NORMAL</c>。</summary>
        Normal = 0,
        /// <summary>风，对应 <c>WEATHER.WIND</c>。</summary>
        Wind = 1,
        /// <summary>雷，对应 <c>WEATHER.THUNDER</c>。</summary>
        Thunder = 2,
        /// <summary>雾，对应 <c>WEATHER.MIST</c>。</summary>
        Mist = 3,
        /// <summary>干旱，对应 <c>WEATHER.DROUGHT</c>。</summary>
        Drought = 4,
        /// <summary>浓雾，对应 <c>WEATHER.MIST_DENSE</c>。</summary>
        MistDense = 5,
        /// <summary>瘟疫，对应 <c>WEATHER.PLAGUE</c>。</summary>
        Plague = 6,
    }

    /// <summary>
    /// 游戏动作，对应按键映射的动作槽（不是虚拟键码），因此跟随玩家的改键设置。
    /// <c>ButtonZ</c> 至 <c>ButtonD</c> 沿用游戏内部的槽名；各值的用途按原版改键界面（<c>Keyconfig_name_*</c>）的叫法写。
    /// </summary>
    public enum GameInputAction
    {
        /// <summary>左方向键，对应 <c>KEY.mvLA</c>。</summary>
        Left,
        /// <summary>右方向键，对应 <c>KEY.mvRA</c>。</summary>
        Right,
        /// <summary>上方向键，对应 <c>KEY.mvTA</c>。</summary>
        Up,
        /// <summary>下方向键，对应 <c>KEY.mvBA</c>。</summary>
        Down,
        /// <summary>跳跃，对应 <c>KEY.mvJUMP</c>。</summary>
        Jump,
        /// <summary>奔跑，对应 <c>KEY.mvRUN</c>。</summary>
        Run,
        /// <summary>查看/对话，对应 <c>KEY.mvCHECK</c>。</summary>
        Check,
        /// <summary>打开游戏菜单，对应 <c>KEY.mvMENU</c>。</summary>
        Menu,
        /// <summary>确定，对应 <c>KEY.mvSUBMIT</c>。</summary>
        Submit,
        /// <summary>取消，对应 <c>KEY.mvCANCEL</c>。</summary>
        Cancel,
        /// <summary>左切换页，对应 <c>KEY.mvLTAB</c>。</summary>
        TabLeft,
        /// <summary>右切换页，对应 <c>KEY.mvRTAB</c>。</summary>
        TabRight,
        /// <summary>添加物品/对话记录（原版改键界面的叫法），对应 <c>KEY.mvADD</c>。</summary>
        Add,
        /// <summary>移除物品/隐藏界面（原版改键界面的叫法），对应 <c>KEY.mvREM</c>。</summary>
        Remove,
        /// <summary>攻击，对应 <c>KEY.mvZ</c>。</summary>
        ButtonZ,
        /// <summary>魔法，对应 <c>KEY.mvX</c>。</summary>
        ButtonX,
        /// <summary>切换目标，对应 <c>KEY.mvC</c>。</summary>
        ButtonC,
        /// <summary>地图，对应 <c>KEY.mvA</c>。</summary>
        ButtonA,
        /// <summary>其他（原版改键界面的叫法），对应 <c>KEY.mvS</c>。</summary>
        ButtonS,
        /// <summary>物品，对应 <c>KEY.mvD</c>。</summary>
        ButtonD,
        /// <summary>闪避，对应 <c>KEY.mvLSH</c>。</summary>
        Shift,
    }

    /// <summary>游戏内的货币，对应 <c>CoinStorage.CTYPE</c> 的 GOLD、CRAFTS、JUICE。0.30 新增的 BAR_SCORE 未列入。</summary>
    public enum GameCurrency
    {
        /// <summary>金币，对应 <c>CTYPE.GOLD</c>。</summary>
        Gold = 0,
        /// <summary>兑锭（英文版叫 Materials），对应 <c>CTYPE.CRAFTS</c>（图标 <c>money_crafts</c>）：在木偶的路边小站卖出物品换得，在那里买东西用。</summary>
        Crafts = 1,
        /// <summary>精萃（英文版叫 Essence），对应 <c>CTYPE.JUICE</c>（图标 <c>money_juice</c>）：在酒吧的秘密贮藏室卖出诺艾儿汁、乳、卵换得，在那里买东西用。</summary>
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
