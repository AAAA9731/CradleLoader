using System;
using evt;
using m2d;
using nel;
using nel.gm;
using UnityEngine;
using CradleLoader.API;
using CradleLoader.EscMenu;
using XX;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        /// <summary>
        /// 游戏能力层的入口。模组拿到的是原版对象本身（<c>PR</c>、<c>NelEnemy</c>、<c>Map2d</c>、<c>ItemStorage</c>、<c>NelItem</c>……），
        /// 原版一行就能做的事直接调原版；这里只提供两样：原版没有的"发生了什么"事件（<see cref="Callbacks"/>），
        /// 以及少数原版做起来麻烦或要绕坑的静态操作。
        /// </summary>
        /// <remarks>
        /// 统一约定：做不到（世界还没建好、原版拒绝）返回 <c>false</c>/<c>null</c>；参数错抛 <see cref="ArgumentException"/>；
        /// 原版自己抛的异常原样抛给调用方。声明为 <c>partial</c>：Enhancer、Skill、Progress、Save/Stores 的静态入口各住一个文件。
        /// </remarks>
        public static partial class Game
        {
            /// <summary>玩家输入的只读查询：只暴露游戏动作而非虚拟键码，天然跟随改键设置，键鼠手柄同一套代码。</summary>
            public static class Input
            {
                /// <summary>获取鼠标当前的屏幕坐标（游戏的 GUI 坐标系，1280×720 基准）。</summary>
                public static Vector2 MousePosition => IN.Mouse;

                /// <summary>获取本帧鼠标滚轮的滚动量。</summary>
                public static Vector2 MouseWheelDelta => IN.MouseWheel;

                /// <summary>判断指定输入动作当前是否正被按下。</summary>
                public static bool IsHeld(GameInputAction action) => InputBinding.Value(action) > 0f;

                /// <summary>判断指定输入动作是否在本帧或缓冲帧内刚刚按下；<paramref name="bufferFrames"/> 为输入缓冲窗口，传 1 表示仅严格按下沿。</summary>
                public static bool WasPressed(GameInputAction action, int bufferFrames = 1)
                {
                    float v = InputBinding.Value(action);
                    int window = bufferFrames < 1 ? 1 : bufferFrames;
                    return v > 0f && v <= window;
                }

                /// <summary>判断指定输入动作是否在本帧刚刚释放；<paramref name="heldFrames"/> 要求按住时长达标（区分轻点与长按），传 0 表示不限制。</summary>
                public static bool WasReleased(GameInputAction action, int heldFrames = 0)
                {
                    // 负值表示刚松开，绝对值为松开后帧数。
                    float v = InputBinding.Value(action);
                    if (v >= 0f || v < -1f)
                    {
                        return false;
                    }

                    return heldFrames <= 0 || InputBinding.LastHeldFrames(action) >= heldFrames;
                }

                /// <summary>获取当前方向输入合成的向量，X/Y 各取 -1/0/1（Y 向下为正，与游戏坐标一致）。</summary>
                public static Vector2 Direction
                {
                    get
                    {
                        float x = (IsHeld(GameInputAction.Right) ? 1f : 0f) - (IsHeld(GameInputAction.Left) ? 1f : 0f);
                        float y = (IsHeld(GameInputAction.Down) ? 1f : 0f) - (IsHeld(GameInputAction.Up) ? 1f : 0f);
                        return new Vector2(x, y);
                    }
                }

                /// <summary>清除指定按键的当前状态（原版 <c>IN.clearKeyState</c>）；<paramref name="onlyPressDown"/> 为真时只清"刚按下"沿，保留持续按住状态。</summary>
                /// <exception cref="ArgumentException"><paramref name="key"/> 为空。</exception>
                public static void ClearState(string key, bool onlyPressDown = true)
                {
                    if (string.IsNullOrEmpty(key))
                    {
                        throw new ArgumentException("Key cannot be empty.", nameof(key));
                    }

                    IN.clearKeyState(key, onlyPressDown);
                }
            }

            /// <summary>游戏资源的加载进度。</summary>
            public static class Assets
            {
                /// <summary>游戏资源（图标、Shader、字体、音频 sheet）是否已全部加载完；此前碰 <c>MTRX.OMI</c> 等会 NullReferenceException。</summary>
                public static bool IsReady => GameSessionRuntime.IsReady;

                /// <summary>
                /// 资源就绪后执行 <paramref name="action"/>：已经就绪时立即执行；否则排队，就绪之后在 CradleLoader 的下一次每帧派发里按注册顺序执行，
                /// 不在原版加载流程的调用栈里跑。排队执行时抛出的异常记进错误日志。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="action"/> 为 <c>null</c>。</exception>
                public static void WhenReady(Action action)
                    => GameSessionRuntime.WhenReady(action ?? throw new ArgumentNullException(nameof(action)));
            }

            /// <summary>游戏语言。</summary>
            public static class Localization
            {
                /// <summary>获取游戏当前使用的语言区域代码（如 <c>"_"</c>/<c>"en"</c>/<c>"zh-cn"</c>）；语言表还没加载时为 <c>null</c>。</summary>
                public static string CurrentLocale => TX.getCurrentFamily()?.key;

                /// <summary>切换游戏当前使用的语言（原版 <c>TX.changeFamily</c>）；切换完成后触发 <see cref="Callbacks.LocaleChanged"/>。</summary>
                /// <exception cref="ArgumentException"><paramref name="locale"/> 为空。</exception>
                public static void Change(string locale)
                {
                    if (string.IsNullOrEmpty(locale))
                    {
                        throw new ArgumentException("Locale cannot be empty.", nameof(locale));
                    }

                    TX.changeFamily(locale);
                }
            }

            /// <summary>世界状态：当前地图与玩家、换图、日夜、天气、危险度、黑暗区域。</summary>
            public static class World
            {
                /// <summary>当前地图；没有加载地图（标题画面、读档中、切图的空档）时为 <c>null</c>。</summary>
                public static Map2d CurrentMap => GameBinding.CurrentMap;

                /// <summary>当前地图上的玩家角色；不在场时为 <c>null</c>。玩家对象跨地图是同一个。</summary>
                public static PR CurrentPlayer => GameBinding.Player;

                /// <summary>
                /// 切换到指定地图并返回新地图（高权限操作，触发事件/淡入淡出/存档时机不受控）；还没进入游戏世界时返回 <c>null</c>。
                /// </summary>
                /// <remarks>
                /// <c>M2DBase.changeMap</c> 自己的 <c>auto_evacuate</c>（默认开）会把玩家 mover 原样搬到新地图，但不会挪动坐标——
                /// 原版正常转场（<c>M2LpMapTransferBase.executeTransfer</c>）在找不到具体传送点时，也是靠 <c>setToDefaultPosition</c>
                /// 兜底把玩家放到新地图的 <c>start</c> 标签点（没有则新地图正中）。这里补的就是这一步，不然玩家会贴在新地图上
                /// 一个跟旧地图坐标数值凑巧相同、但很可能出界或卡墙的位置。
                /// </remarks>
                /// <exception cref="ArgumentException"><paramref name="mapKey"/> 为空，或本版本没有该地图。</exception>
                public static Map2d ChangeMap(string mapKey)
                {
                    if (string.IsNullOrEmpty(mapKey))
                    {
                        throw new ArgumentException("Map key cannot be empty.", nameof(mapKey));
                    }

                    M2DBase m2d = M2DBase.Instance;
                    if (m2d == null)
                    {
                        return null;
                    }

                    Map2d target = FindMap(m2d, mapKey)
                        ?? throw new ArgumentException($"No such map in this game version: {mapKey}.", nameof(mapKey));
                    Map2d changed = m2d.changeMap(target) ?? target;
                    GameBinding.Player?.setToDefaultPosition(no_set_camera: false, changed);
                    return changed;
                }

                /// <summary>本版本是否存在该地图，不切换、不产生任何副作用；还没进入游戏世界时返回 <c>false</c>。</summary>
                public static bool HasMap(string mapKey)
                {
                    M2DBase m2d = M2DBase.Instance;
                    return !string.IsNullOrEmpty(mapKey) && m2d != null && FindMap(m2d, mapKey) != null;
                }

                static Map2d FindMap(M2DBase m2d, string mapKey) => m2d.getMapObject()?.Get(mapKey);

                /// <summary>当前是否处于夜晚状态；日夜控制器还没建好时为 <c>false</c>。</summary>
                public static bool IsNight => GameBinding.Night?.isNight() ?? false;

                /// <summary>当前是否正在下指定天气（可以同时有多种天气生效）；日夜控制器还没建好时为 <c>false</c>。</summary>
                public static bool HasWeather(GameWeather weather)
                    => GameBinding.Night?.hasWeather((WeatherItem.WEATHER)(uint)weather) ?? false;

                /// <summary>
                /// 强制设置指定天气并返回是否生效；走游戏的"临时天气"通道，因为直接改写基础天气会在下次日夜推进时被抹掉。
                /// <see cref="GameWeather.Normal"/> 按"清除天气"处理。日夜控制器还没建好时返回 <c>false</c>。
                /// </summary>
                /// <exception cref="ArgumentException"><paramref name="weather"/> 不是本枚举定义的值。</exception>
                public static bool SetWeather(GameWeather weather)
                {
                    if (!Enum.IsDefined(typeof(GameWeather), weather))
                    {
                        throw new ArgumentException($"Unknown weather: {weather}.", nameof(weather));
                    }

                    NightController night = GameBinding.Night;
                    if (night == null)
                    {
                        return false;
                    }

                    if (weather == GameWeather.Normal)
                    {
                        night.initTemporaryWeather(TemporaryWeatherFlagKey, -1);
                        night.clearWeather();
                        return true;
                    }

                    // 位掩码与 WeatherChangedEventArgs.Has 同一约定，写入后回读确认。
                    night.initTemporaryWeather(TemporaryWeatherFlagKey, 1 << (int)weather);
                    return HasWeather(weather);
                }

                /// <summary>清除当前天气效果；日夜控制器还没建好时返回 <c>false</c>。</summary>
                public static bool ClearWeather()
                {
                    NightController night = GameBinding.Night;
                    night?.clearWeather();
                    return night != null;
                }

                /// <summary>随机重新选择当前天气；日夜控制器还没建好时返回 <c>false</c>。</summary>
                public static bool ShuffleWeather()
                {
                    NightController night = GameBinding.Night;
                    night?.weatherShuffle();
                    return night != null;
                }

                /// <summary>获取当前危险等级：算敌人强度用的 0–10 浮点尺度，非玩家状态页显示值（那个用 <see cref="GetDangerMeter"/>）；控制器还没建好时为 0。</summary>
                public static float DangerLevel => GameBinding.Night?.getDangerLevel() ?? 0f;

                /// <summary>
                /// 获取当前危险度计数值，也就是玩家在状态页/传送确认框上看到的那个数；控制器还没建好时为 0。
                /// <paramref name="real"/> 为真时不含手动附加值。
                /// </summary>
                public static int GetDangerMeter(bool real = true, bool raw = false)
                    => GameBinding.Night?.getDangerMeterVal(real, raw) ?? 0;

                /// <summary>获取手动附加的危险度；控制器还没建好时为 0。</summary>
                public static int DangerBonus => GameBinding.Night?.getDangerAddedVal() ?? 0;

                /// <summary>设置手动附加的危险度（0–45，游戏内部会截断）；基础危险度无法从外部安全改写。控制器还没建好时返回 <c>false</c>。</summary>
                /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> 为负数。</exception>
                public static bool SetDangerBonus(int value)
                {
                    if (value < 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(value), value, "Danger bonus cannot be negative.");
                    }

                    NightController night = GameBinding.Night;
                    night?.setAdditionalDangerLevelManual(value);
                    return night != null;
                }

                /// <summary>设置夜晚系统记录的战斗次数（危险度的推进会参考它）；控制器还没建好时返回 <c>false</c>。</summary>
                public static bool SetBattleCount(int count)
                {
                    NightController night = GameBinding.Night;
                    night?.setBattleCount(count);
                    return night != null;
                }

                /// <summary>当前地图是否处于黑暗区域；还没进入游戏世界时为 <c>false</c>。</summary>
                public static bool IsDark => M2DBase.Instance?.map_dark_area ?? false;

                /// <summary>
                /// 开关当前地图的黑暗区域（原版事件指令 <c>DARK_ACTIVATE</c>/<c>DARK_DEACTIVATE</c> 的效果）；还没进入游戏世界时返回 <c>false</c>。
                /// 0.30 起黑暗区域是 0~1 的强度，这里写 1/0，与原版指令一致。
                /// </summary>
                public static bool SetDark(bool enabled)
                {
                    M2DBase m2d = M2DBase.Instance;
                    if (m2d == null)
                    {
                        return false;
                    }

#if AIC_030_OR_GREATER
                    m2d.map_dark_area_level = enabled ? 1f : 0f;
#else
                    m2d.map_dark_area = enabled;
#endif
                    return true;
                }

                /// <summary>CradleLoader 设置临时天气时使用的旗标 key，避免和游戏自己的临时天气互相顶掉。</summary>
                const string TemporaryWeatherFlagKey = "cl_weather";
            }

            /// <summary>物品定义的查询入口。</summary>
            public static class Items
            {
                /// <summary>按物品键名取得原版物品定义；本版本没有这个物品、或物品表还没建好时返回 <c>null</c>（不写游戏日志）。</summary>
                public static NelItem Find(string itemKey)
                    => string.IsNullOrEmpty(itemKey) || NelItem.OData == null ? null : NelItem.GetById(itemKey, no_error: true);
            }

            /// <summary>四个物品存储容器。物品管理器还没建好（标题画面、读档中）时都为 <c>null</c>。</summary>
            public static class Inventory
            {
                /// <summary>主物品栏。</summary>
                public static ItemStorage Main => GameBinding.Inventory;

                /// <summary>贵重物品栏。</summary>
                public static ItemStorage Precious => GameBinding.PreciousStorage;

                /// <summary>强化物品（插件）栏。</summary>
                public static ItemStorage Enhancer => GameBinding.EnhancerStorage;

                /// <summary>住宅仓库。</summary>
                public static ItemStorage House => GameBinding.HouseStorage;
            }

            /// <summary>
            /// 游戏内 ESC 菜单：打开请求与 CradleLoader 自定义分类。菜单对象本身是原版的 <c>UiGameMenu</c>，其余查询直接读它。
            /// </summary>
            public static class Menu
            {
                /// <summary>菜单当前是否真正激活；只回答真实状态，待处理的打开请求不算已打开。</summary>
                public static bool IsOpen => GameBinding.Menu?.isActive() ?? false;

                /// <summary>当前激活的游戏菜单；没有激活（含打开请求还在排队）时为 <c>null</c>。</summary>
                public static UiGameMenu Current
                {
                    get
                    {
                        UiGameMenu menu = GameBinding.Menu;
                        return menu != null && menu.isActive() ? menu : null;
                    }
                }

                /// <summary>
                /// 请求打开游戏菜单，走原版 <c>menu_open</c> 的正常请求流程（不直接调用 <c>UiGameMenu.activate()</c>），
                /// 实际打开以 <see cref="Callbacks.GameMenuOpened"/> 为准。请求被接受（含已经打开、已有请求在排队）返回 <c>true</c>；
                /// 世界未就绪或当前状态不允许打开菜单时返回 <c>false</c>。
                /// </summary>
                public static bool Open()
                {
                    NelM2DBase m2d = GameBinding.NelM2D;
                    if (m2d == null || m2d.GM == null || m2d.curMap == null || m2d.PlayerNoel == null)
                    {
                        return false;
                    }

                    if (m2d.GM.isActive() || m2d.menu_open_ == NelM2DBase.MENU_OPEN.OPEN)
                    {
                        return true;
                    }

                    if (!m2d.can_open_gamemenu || !m2d.pre_map_active || m2d.transferring_game_stopping || m2d.Freezer.isPausing())
                    {
                        return false;
                    }

                    m2d.menu_open = NelM2DBase.MENU_OPEN.OPEN;
                    return m2d.menu_open_ == NelM2DBase.MENU_OPEN.OPEN;
                }

                /// <summary>在游戏菜单左侧追加一个自定义分类，内容用 <paramref name="buildContent"/> 通过 Designer API 填充。</summary>
                /// <param name="name">分类内部标识，仅作标记，不要求唯一</param>
                /// <param name="displayName">左侧分类按钮显示文案；写 <c>&amp;&amp;key</c> 按当前语言求值，切换语言后跟着变</param>
                /// <param name="buildContent">分类被打开时如何填充内容区</param>
                /// <param name="canEnter">是否允许进入该分类；返回 false 时表现为原版"锁定"效果</param>
                /// <param name="insertIndex">插入位置（0 为原版分类之后第一个），-1 表示追加到最后</param>
                /// <returns>分配到的 <c>CATEG</c> 整数值（自定义分类从 12 起，注册后不变）</returns>
                /// <exception cref="ArgumentNullException"><paramref name="buildContent"/> 为 <c>null</c>。</exception>
                /// <exception cref="ArgumentException">插入位置非法。</exception>
                public static int AddCategory(
                    string name, string displayName, Action<UiBoxDesigner> buildContent, Func<bool> canEnter = null, int insertIndex = -1)
                    => GameMenuCategories.Add(name, displayName, buildContent, canEnter, insertIndex);
            }

            /// <summary>剧情事件。正在运行的事件是 <c>EV.curEv</c>，其余状态（内容表、跳过设置……）都在原版静态类 <c>EV</c> 上。</summary>
            public static class Events
            {
                /// <summary>
                /// 把指定事件排进事件栈末尾并返回原版的事件读取器；当前没有事件在跑时它会立刻开始（返回前可能已经演完）。
                /// 真正开始运行以 <see cref="Callbacks.EventOpened"/> 为准。
                /// </summary>
                /// <exception cref="ArgumentException"><paramref name="eventKey"/> 为空。</exception>
                public static EvReader Start(string eventKey)
                {
                    if (string.IsNullOrEmpty(eventKey))
                    {
                        throw new ArgumentException("Event key cannot be empty.", nameof(eventKey));
                    }

                    return EV.stack(eventKey, 0, -1, null, null);
                }

                /// <summary>
                /// 把指定事件插到事件栈最前面，并结束当前事件让它接着运行；返回它的事件读取器。
                /// 当前事件拒绝关闭时返回 <c>null</c>（新事件仍留在栈顶，等当前事件结束后运行）。
                /// </summary>
                /// <exception cref="ArgumentException"><paramref name="eventKey"/> 为空。</exception>
                public static EvReader Change(string eventKey)
                {
                    if (string.IsNullOrEmpty(eventKey))
                    {
                        throw new ArgumentException("Event key cannot be empty.", nameof(eventKey));
                    }

                    bool hadActiveEvent = EV.isActive(true);
                    EvReader reader = EV.stack(eventKey, 0, 0, null, null);
                    if (hadActiveEvent)
                    {
                        if (!EV.evEnd(false))
                        {
                            return null;
                        }

                        EV.evStart();
                    }

                    return reader;
                }
            }

            /// <summary>任务。任务定义是 <c>QuestTracker.Quest</c>，追踪列表里的一行是 <c>QuestTracker.QuestProgress</c>。</summary>
            public static class Quests
            {
                /// <summary>任务追踪器；世界还没建好时为 <c>null</c>。</summary>
                public static QuestTracker Tracker => GameBinding.Quests;

                /// <summary>按任务键名取得原版任务定义；本版本没有这个任务、或任务系统还没建好时返回 <c>null</c>（不写游戏日志）。</summary>
                public static QuestTracker.Quest Find(string questKey)
                    => string.IsNullOrEmpty(questKey) ? null : GameBinding.Quests?.Get(questKey, no_error: true);

                /// <summary>
                /// 取得任务当前的进度行；不在进行中列表里（<paramref name="includeFinished"/> 为真时也不在已完成列表里）时返回 <c>null</c>。
                /// 是否已完成用原版的 <c>Progress.finished</c>。
                /// </summary>
                public static QuestTracker.QuestProgress GetProgress(string questKey, bool includeFinished = true)
                {
                    QuestTracker tracker = GameBinding.Quests;
                    QuestTracker.Quest quest = Find(questKey);
                    return tracker == null || quest == null ? null : tracker.getProgressObject(quest, includeFinished);
                }

                /// <summary>任务栏顶上的重点任务；追踪列表为空或世界还没建好时为 <c>null</c>。</summary>
                public static QuestTracker.QuestProgress Head => GameBinding.Quests?.getHeadQuest();

                /// <summary>
                /// 移除任务，与原版 <c>QuestTracker.remove</c> 同一语义：总是从进行中列表删；<paramref name="alsoFinished"/> 为真时连已完成列表也删。
                /// 返回是否真的删掉了东西（删掉时触发 <see cref="Callbacks.QuestRemoved"/>）；本版本没有这个任务、或任务系统还没建好时返回 <c>false</c>。
                /// </summary>
                /// <exception cref="ArgumentException"><paramref name="questKey"/> 为空。</exception>
                public static bool Remove(string questKey, bool alsoFinished = false)
                {
                    if (string.IsNullOrEmpty(questKey))
                    {
                        throw new ArgumentException("Quest key cannot be empty.", nameof(questKey));
                    }

                    QuestTracker tracker = GameBinding.Quests;
                    QuestTracker.Quest quest = Find(questKey);
                    if (tracker == null || quest == null)
                    {
                        return false;
                    }

                    bool present = tracker.getProgressObject(quest, false) != null
                                   || (alsoFinished && tracker.getProgressObject(quest, true) != null);
                    if (!present)
                    {
                        return false;
                    }

                    tracker.remove(questKey, alsoFinished);
                    return true;
                }
            }

            /// <summary>
            /// 金钱。<c>Add</c> 与 <c>Spend</c> 刻意分开而不是一个带正负号的方法：
            /// "付不起"是调用方必须处理的正常分支，不是一次失败。
            /// </summary>
            public static class Economy
            {
                /// <summary>获取单种货币在游戏中的最大持有量。</summary>
                public static uint MaxAmount => CoinStorage.MAX_COUNT;

                /// <summary>获取指定货币的当前持有量。</summary>
                /// <exception cref="ArgumentException"><paramref name="currency"/> 不是本枚举定义的值。</exception>
                public static uint GetAmount(GameCurrency currency) => CoinStorage.getCount(ToNative(currency));

                /// <summary>增加指定货币并返回变动后的余额（超出上限的部分由原版截断）。</summary>
                /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> 为负数。</exception>
                /// <exception cref="ArgumentException"><paramref name="currency"/> 不是本枚举定义的值。</exception>
                public static uint Add(GameCurrency currency, int amount)
                {
                    CoinStorage.CTYPE type = ToNative(currency);
                    if (amount < 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(amount), amount, "Use Spend to reduce money.");
                    }

                    if (amount > 0)
                    {
                        CoinStorage.addCount(amount, type);
                    }

                    return CoinStorage.getCount(type);
                }

                /// <summary>扣除指定货币并返回是否扣成；余额不足时一分不扣并返回 <c>false</c>，避免部分扣款无法回滚。</summary>
                /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> 为负数。</exception>
                /// <exception cref="ArgumentException"><paramref name="currency"/> 不是本枚举定义的值。</exception>
                public static bool Spend(GameCurrency currency, int amount)
                {
                    CoinStorage.CTYPE type = ToNative(currency);
                    if (amount < 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(amount), amount, "Use Add to increase money.");
                    }

                    if (CoinStorage.getCount(type) < (uint)amount)
                    {
                        return false;
                    }

                    if (amount > 0)
                    {
                        CoinStorage.reduceCount(amount, type);
                    }

                    return true;
                }

                static CoinStorage.CTYPE ToNative(GameCurrency currency)
                {
                    if (!Enum.IsDefined(typeof(GameCurrency), currency))
                    {
                        throw new ArgumentException($"Unknown currency: {currency}.", nameof(currency));
                    }

                    return (CoinStorage.CTYPE)(int)currency;
                }
            }

            /// <summary>音效与背景音乐。音量直接读写原版 <c>SND.volume</c> 等静态属性。</summary>
            public static class Audio
            {
                /// <summary>
                /// 用一个新建的原版播放器播放指定音效并返回它；同时在播的音效已达上限、或原版没有播起来时返回 <c>null</c>。
                /// 播放器播完（循环音效停下）后由 CradleLoader 回收（<c>Dispose</c>），世界卸载时也会停掉回收，之后不要再用。
                /// </summary>
                /// <exception cref="ArgumentException"><paramref name="cue"/> 为空。</exception>
                public static SndPlayer Play(string cue, bool loop = false)
                {
                    if (string.IsNullOrEmpty(cue))
                    {
                        throw new ArgumentException("Cue cannot be empty.", nameof(cue));
                    }

                    return GameAudioRuntime.Play(cue, loop);
                }

                /// <summary>背景音乐。音频系统初始化（前台播放器建好）之前，控制操作返回 <c>false</c>，读取返回空值。</summary>
                public static class Bgm
                {
                    /// <summary>加载指定背景音乐资源。<paramref name="timing"/> 是它所属的音频 sheet。</summary>
                    /// <exception cref="ArgumentException"><paramref name="cue"/> 为空。</exception>
                    public static bool Load(string timing, string cue)
                    {
                        RequireCue(cue);
                        return Control(() => BGM.load(timing, cue, true));
                    }

                    /// <summary>开始播放已加载的背景音乐。</summary>
                    public static bool Play() => Control(static () => BGM.play(0f));

                    /// <summary>停止当前背景音乐。</summary>
                    public static bool Stop() => Control(static () => BGM.stop(false, true));

                    /// <summary>让当前背景音乐在 <paramref name="seconds"/> 秒内渐入播放。</summary>
                    public static bool FadeIn(float seconds) => Control(() => BGM.fadein(100f, ToFrames(seconds)));

                    /// <summary>让当前背景音乐在 <paramref name="seconds"/> 秒内渐出停止。</summary>
                    public static bool FadeOut(float seconds) => Control(() => BGM.fadeout(0f, ToFrames(seconds), true));

                    /// <summary>把当前背景音乐替换为指定曲目；<paramref name="immediate"/> 为真时不做淡入淡出，直接切换。</summary>
                    /// <exception cref="ArgumentException"><paramref name="cue"/> 为空。</exception>
                    public static bool Replace(string timing, string cue, bool immediate = false)
                    {
                        RequireCue(cue);
                        return Control(() =>
                        {
                            BGM.load(timing, cue, true);
                            float fade = immediate ? 0f : DefaultFadeFrames;
                            BGM.replace(fade, fade, true, true);
                        });
                    }

                    /// <summary>判断背景音乐当前是否正在播放。</summary>
                    public static bool IsPlaying => BGM.CurPl != null && BGM.isFrontPlaying();

                    /// <summary>获取当前前台背景音乐的曲目信息；没有曲目时为 <c>null</c>。</summary>
                    public static GameBgmTrack CurrentTrack
                    {
                        get
                        {
                            if (BGM.CurPl == null)
                            {
                                return null;
                            }

                            BGM.getFrontBgm(out string timing, out string cue);
                            return string.IsNullOrEmpty(cue) ? null : new GameBgmTrack(timing, cue);
                        }
                    }

                    /// <summary>不指定时长时的淡入淡出帧数（2 秒）。</summary>
                    const float DefaultFadeFrames = 120f;

                    /// <summary>游戏的淡入淡出参数以帧计（60 帧 = 1 秒）；公开签名用秒，在这里换算一次。</summary>
                    static float ToFrames(float seconds) => seconds <= 0f ? 0f : seconds * 60f;

                    static void RequireCue(string cue)
                    {
                        if (string.IsNullOrEmpty(cue))
                        {
                            throw new ArgumentException("Cue cannot be empty.", nameof(cue));
                        }
                    }

                    static bool Control(Action action)
                    {
                        if (BGM.CurPl == null)
                        {
                            return false;
                        }

                        action();
                        return true;
                    }
                }
            }

            /// <summary>
            /// 全部是静态事件，用 <c>+=</c> 订阅、<c>-=</c> 退订；处理函数的 sender 恒为 <c>null</c>，负荷里的游戏对象就是原版对象。
            /// 原来挂在某个实例上的事件（某个角色挨打、某个存储进出物品……）也是静态的，按负荷里的对象自己过滤。
            /// </summary>
            /// <remarks>
            /// <para>
            /// 事件是<b>同步</b>派发的：补丁在原版写入的那一刻、在原版的调用栈里当场调用订阅者，负荷里的对象此刻一定还活着。
            /// 代价是订阅者跑在原版流程中间：不要在回调里做重活，不要在回调里再触发同一类事件
            /// （"值变化"类事件在回调里又改了同一项状态时，会在本轮发布结束后补发，但最多补几轮）。需要等原版流程跑完再做的事，自己排到下一帧。
            /// </para>
            /// <para>
            /// 单个处理函数抛出的异常记进错误日志，不影响其它处理函数，也不打断原版流程。
            /// 新游戏/读档整体重建世界期间的状态变化（余额、天气、插件、技能、角色状态等）不发布：存档里的初值不算一次变化。
            /// 静态事件不会自动退订，模组卸载时需自己 <c>-=</c>。
            /// </para>
            /// </remarks>
            public static class Callbacks
            {
                // ── 世界生命周期与存档 ─────────────────────────────────────────────────

                /// <summary>世界建好后触发：新游戏或读档（含在游戏菜单里读档）都只发这一次，数据（存档、背包、玩家）已经就位，地图随后才打开（见 <see cref="MapChanged"/>）。</summary>
                public static event EventHandler<WorldStartedEventArgs> WorldStarted
                {
                    add => GameCallbackChannels.WorldStarted.Add(value);
                    remove => GameCallbackChannels.WorldStarted.Remove(value);
                }

                /// <summary>世界卸载前触发：回标题，或在游戏菜单里读档、丢掉当前世界之前。与 <see cref="WorldStarted"/> 成对出现。</summary>
                public static event EventHandler<WorldEndedEventArgs> WorldEnded
                {
                    add => GameCallbackChannels.WorldEnded.Add(value);
                    remove => GameCallbackChannels.WorldEnded.Remove(value);
                }

                /// <summary>存档读取失败后触发（随后原版会落回新游戏，<see cref="WorldStarted"/> 的 <c>IsFromSave</c> 为 <c>false</c>）。</summary>
                public static event EventHandler<SaveFailedEventArgs> SaveFailed
                {
                    add => GameCallbackChannels.SaveFailed.Add(value);
                    remove => GameCallbackChannels.SaveFailed.Remove(value);
                }

                /// <summary>存档文件写入结束后触发，成败看 <c>Succeeded</c>。</summary>
                public static event EventHandler<SaveWrittenEventArgs> SaveWritten
                {
                    add => GameCallbackChannels.SaveWritten.Add(value);
                    remove => GameCallbackChannels.SaveWritten.Remove(value);
                }

                /// <summary>自动保存流程结束后触发。</summary>
                public static event EventHandler<AutosaveCompletedEventArgs> AutosaveCompleted
                {
                    add => GameCallbackChannels.AutosaveCompleted.Add(value);
                    remove => GameCallbackChannels.AutosaveCompleted.Remove(value);
                }

                // ── 语言与输入 ─────────────────────────────────────────────────────

                /// <summary>游戏语言切换完成后触发。</summary>
                public static event EventHandler<LocaleChangedEventArgs> LocaleChanged
                {
                    add => GameCallbackChannels.LocaleChanged.Add(value);
                    remove => GameCallbackChannels.LocaleChanged.Remove(value);
                }

                /// <summary>任一输入动作被按下后触发。</summary>
                public static event EventHandler<ActionPressedEventArgs> ActionPressed
                {
                    add => GameCallbackChannels.ActionPressed.Add(value);
                    remove => GameCallbackChannels.ActionPressed.Remove(value);
                }

                /// <summary>任一输入动作被释放后触发。</summary>
                public static event EventHandler<ActionReleasedEventArgs> ActionReleased
                {
                    add => GameCallbackChannels.ActionReleased.Add(value);
                    remove => GameCallbackChannels.ActionReleased.Remove(value);
                }

                // ── 地图 ────────────────────────────────────────────────────────

                /// <summary>当前地图变了之后触发。游戏切图分两步：先关旧图（<c>Current</c> 为 <c>null</c>），再打开新图（<c>Previous</c> 为 <c>null</c>），所以切一次图会收到两次；回标题时只有关图那一次。打开那一次发生在原版切图流程中间，玩家可能还没落位。</summary>
                public static event EventHandler<MapChangedEventArgs> MapChanged
                {
                    add => GameCallbackChannels.MapChanged.Add(value);
                    remove => GameCallbackChannels.MapChanged.Remove(value);
                }

                /// <summary>任一地图关闭完成后触发（含子地图等非当前地图，按 <c>Map</c> 自己过滤）。</summary>
                public static event EventHandler<MapEventArgs> MapClosed
                {
                    add => GameCallbackChannels.MapClosed.Add(value);
                    remove => GameCallbackChannels.MapClosed.Remove(value);
                }

                /// <summary>当前地图的动作逻辑初始化完成后触发（打开后一次，贴图集重建后会再来一次）。</summary>
                public static event EventHandler<MapEventArgs> MapActionInitialized
                {
                    add => GameCallbackChannels.MapActionInitialized.Add(value);
                    remove => GameCallbackChannels.MapActionInitialized.Remove(value);
                }

                /// <summary>当前地图的动作逻辑关闭后触发（关图时、贴图集重建时）。</summary>
                public static event EventHandler<MapEventArgs> MapActionClosed
                {
                    add => GameCallbackChannels.MapActionClosed.Add(value);
                    remove => GameCallbackChannels.MapActionClosed.Remove(value);
                }

                // ── 日夜、天气、危险度 ─────────────────────────────────────────────────

                /// <summary>昼夜状态发生变化后触发。</summary>
                public static event EventHandler<DayNightChangedEventArgs> DayNightChanged
                {
                    add => GameCallbackChannels.DayNightChanged.Add(value);
                    remove => GameCallbackChannels.DayNightChanged.Remove(value);
                }

                /// <summary>夜晚等级发生变化后触发。</summary>
                public static event EventHandler<NightLevelChangedEventArgs> NightLevelChanged
                {
                    add => GameCallbackChannels.NightLevelChanged.Add(value);
                    remove => GameCallbackChannels.NightLevelChanged.Remove(value);
                }

                /// <summary>危险度发生变化后触发。</summary>
                public static event EventHandler<DangerLevelChangedEventArgs> DangerLevelChanged
                {
                    add => GameCallbackChannels.DangerLevelChanged.Add(value);
                    remove => GameCallbackChannels.DangerLevelChanged.Remove(value);
                }

                /// <summary>当前天气组合发生变化后触发。</summary>
                public static event EventHandler<WeatherChangedEventArgs> WeatherChanged
                {
                    add => GameCallbackChannels.WeatherChanged.Add(value);
                    remove => GameCallbackChannels.WeatherChanged.Remove(value);
                }

                // ── 剧情事件与菜单 ───────────────────────────────────────────────────

                /// <summary>剧情事件通过开场检查、真正开始运行时触发；只是排进事件栈不算。</summary>
                public static event EventHandler<StoryEventArgs> EventOpened
                {
                    add => GameCallbackChannels.EventOpened.Add(value);
                    remove => GameCallbackChannels.EventOpened.Remove(value);
                }

                /// <summary>发过 <see cref="EventOpened"/> 的剧情事件结束后触发。原版正常演完与被停止、被切换走的是同一个出口，分不出来，负荷里不带这个区分。</summary>
                public static event EventHandler<StoryEventArgs> EventClosed
                {
                    add => GameCallbackChannels.EventClosed.Add(value);
                    remove => GameCallbackChannels.EventClosed.Remove(value);
                }

                /// <summary>游戏菜单打开完成后触发。</summary>
                public static event EventHandler<GameMenuEventArgs> GameMenuOpened
                {
                    add => GameCallbackChannels.GameMenuOpened.Add(value);
                    remove => GameCallbackChannels.GameMenuOpened.Remove(value);
                }

                /// <summary>游戏菜单关闭后触发。</summary>
                public static event EventHandler<GameMenuEventArgs> GameMenuClosed
                {
                    add => GameCallbackChannels.GameMenuClosed.Add(value);
                    remove => GameCallbackChannels.GameMenuClosed.Remove(value);
                }

                // ── 物品、存储与货币 ──────────────────────────────────────────────────

                /// <summary>物品被记录为已获得后触发（原版 <c>NelItemManager.getItem</c>）。</summary>
                public static event EventHandler<ItemObtainedEventArgs> ItemObtained
                {
                    add => GameCallbackChannels.ItemObtained.Add(value);
                    remove => GameCallbackChannels.ItemObtained.Remove(value);
                }

                /// <summary>地图上生成掉落物后触发。</summary>
                public static event EventHandler<DropCreatedEventArgs> DropCreated
                {
                    add => GameCallbackChannels.DropCreated.Add(value);
                    remove => GameCallbackChannels.DropCreated.Remove(value);
                }

                /// <summary>物品实际加入任一存储后触发（预演不算）；按 <c>Storage</c> 自己过滤。</summary>
                public static event EventHandler<InventoryChangedEventArgs> ItemAdded
                {
                    add => GameCallbackChannels.ItemAdded.Add(value);
                    remove => GameCallbackChannels.ItemAdded.Remove(value);
                }

                /// <summary>物品实际从任一存储移除后触发；数量按前后差算。</summary>
                public static event EventHandler<InventoryChangedEventArgs> ItemRemoved
                {
                    add => GameCallbackChannels.ItemRemoved.Add(value);
                    remove => GameCallbackChannels.ItemRemoved.Remove(value);
                }

                /// <summary>两个存储之间的物品转移完成后触发。</summary>
                public static event EventHandler<ItemsTransferredEventArgs> ItemsTransferred
                {
                    add => GameCallbackChannels.ItemsTransferred.Add(value);
                    remove => GameCallbackChannels.ItemsTransferred.Remove(value);
                }

                /// <summary>非空存储被清空后触发；清空前已经是空的、新游戏/读档重建期间、<c>copyFrom</c>/<c>readBinaryFrom</c> 整体覆盖时都不触发。</summary>
                public static event EventHandler<StorageClearedEventArgs> StorageCleared
                {
                    add => GameCallbackChannels.StorageCleared.Add(value);
                    remove => GameCallbackChannels.StorageCleared.Remove(value);
                }

                /// <summary>物品实际被使用后触发（结果码非零）。</summary>
                public static event EventHandler<ItemUsedEventArgs> ItemUsed
                {
                    add => GameCallbackChannels.ItemUsed.Add(value);
                    remove => GameCallbackChannels.ItemUsed.Remove(value);
                }

                /// <summary>任一货币余额实际变化后触发。</summary>
                public static event EventHandler<MoneyChangedEventArgs> MoneyChanged
                {
                    add => GameCallbackChannels.MoneyChanged.Add(value);
                    remove => GameCallbackChannels.MoneyChanged.Remove(value);
                }

                // ── 任务与剧情旗标 ───────────────────────────────────────────────────

                /// <summary>任务首次进入追踪列表后触发。</summary>
                public static event EventHandler<QuestChangedEventArgs> QuestStarted
                {
                    add => GameCallbackChannels.QuestStarted.Add(value);
                    remove => GameCallbackChannels.QuestStarted.Remove(value);
                }

                /// <summary>任务阶段实际变化后触发，覆盖原版所有改阶段的路径；收集物不够时原版会把阶段往回调，这时也会触发。</summary>
                public static event EventHandler<QuestChangedEventArgs> QuestUpdated
                {
                    add => GameCallbackChannels.QuestUpdated.Add(value);
                    remove => GameCallbackChannels.QuestUpdated.Remove(value);
                }

                /// <summary>任务阶段首次达到完成阶段后触发（紧跟在同一次的 <see cref="QuestUpdated"/> 之后）。</summary>
                public static event EventHandler<QuestChangedEventArgs> QuestCompleted
                {
                    add => GameCallbackChannels.QuestCompleted.Add(value);
                    remove => GameCallbackChannels.QuestCompleted.Remove(value);
                }

                /// <summary>任务的进度行确实被移除后触发；什么都没删到时不触发。</summary>
                public static event EventHandler<QuestRemovedEventArgs> QuestRemoved
                {
                    add => GameCallbackChannels.QuestRemoved.Add(value);
                    remove => GameCallbackChannels.QuestRemoved.Remove(value);
                }

                /// <summary>任务栏顶上的重点任务变化后触发。</summary>
                public static event EventHandler<FocusedQuestChangedEventArgs> FocusedQuestChanged
                {
                    add => GameCallbackChannels.FocusedQuestChanged.Add(value);
                    remove => GameCallbackChannels.FocusedQuestChanged.Remove(value);
                }

                /// <summary>剧情旗标值实际变化后触发。</summary>
                public static event EventHandler<StoryFlagChangedEventArgs> StoryFlagChanged
                {
                    add => GameCallbackChannels.StoryFlagChanged.Add(value);
                    remove => GameCallbackChannels.StoryFlagChanged.Remove(value);
                }

                // ── 音频 ────────────────────────────────────────────────────────

                /// <summary>当前背景音乐曲目发生变化后触发。</summary>
                public static event EventHandler<BgmChangedEventArgs> BgmChanged
                {
                    add => GameCallbackChannels.BgmChanged.Add(value);
                    remove => GameCallbackChannels.BgmChanged.Remove(value);
                }

                /// <summary>背景音乐播放/停止状态变化后触发。播放状态由 CRI 播放器自己推进、没有托管层写入点，在原版每帧的 BGM 更新里读取。</summary>
                public static event EventHandler<BgmPlaybackChangedEventArgs> BgmPlaybackChanged
                {
                    add => GameCallbackChannels.BgmPlaybackChanged.Add(value);
                    remove => GameCallbackChannels.BgmPlaybackChanged.Remove(value);
                }

                /// <summary>经 <see cref="Audio.Play"/> 播放的音效成功开始播放后触发。</summary>
                public static event EventHandler<SoundPlayedEventArgs> SoundPlayed
                {
                    add => GameCallbackChannels.SoundPlayed.Add(value);
                    remove => GameCallbackChannels.SoundPlayed.Remove(value);
                }

                /// <summary>任一音量通道数值发生变化后触发。</summary>
                public static event EventHandler<VolumeChangedEventArgs> VolumeChanged
                {
                    add => GameCallbackChannels.VolumeChanged.Add(value);
                    remove => GameCallbackChannels.VolumeChanged.Remove(value);
                }

                // ── 角色与战斗（全部角色共用，按 Target 自己过滤） ───────────────────────────────

                /// <summary>玩家或敌人的一次顶层伤害结算（<c>applyDamage</c>）造成实际损失后触发。</summary>
                public static event EventHandler<DamageAppliedEventArgs> DamageApplied
                {
                    add => GameCallbackChannels.DamageApplied.Add(value);
                    remove => GameCallbackChannels.DamageApplied.Remove(value);
                }

                /// <summary>任一角色实际损失体力值后触发。</summary>
                public static event EventHandler<HpDamageAppliedEventArgs> HpDamageApplied
                {
                    add => GameCallbackChannels.HpDamageApplied.Add(value);
                    remove => GameCallbackChannels.HpDamageApplied.Remove(value);
                }

                /// <summary>任一角色实际损失魔力值后触发。</summary>
                public static event EventHandler<MpDamageAppliedEventArgs> MpDamageApplied
                {
                    add => GameCallbackChannels.MpDamageApplied.Add(value);
                    remove => GameCallbackChannels.MpDamageApplied.Remove(value);
                }

                /// <summary>任一角色实际恢复体力值或魔力值后触发。</summary>
                public static event EventHandler<RecoveryAppliedEventArgs> RecoveryApplied
                {
                    add => GameCallbackChannels.RecoveryApplied.Add(value);
                    remove => GameCallbackChannels.RecoveryApplied.Remove(value);
                }

                /// <summary>玩家或敌人被施加击退速度后触发。</summary>
                public static event EventHandler<KnockbackAppliedEventArgs> KnockbackApplied
                {
                    add => GameCallbackChannels.KnockbackApplied.Add(value);
                    remove => GameCallbackChannels.KnockbackApplied.Remove(value);
                }

                /// <summary>任一角色新增状态效果后触发。</summary>
                public static event EventHandler<StatusChangedEventArgs> StatusAdded
                {
                    add => GameCallbackChannels.StatusAdded.Add(value);
                    remove => GameCallbackChannels.StatusAdded.Remove(value);
                }

                /// <summary>任一角色已有的状态效果被刷新后触发。</summary>
                public static event EventHandler<StatusChangedEventArgs> StatusRefreshed
                {
                    add => GameCallbackChannels.StatusRefreshed.Add(value);
                    remove => GameCallbackChannels.StatusRefreshed.Remove(value);
                }

                /// <summary>任一角色的状态效果被移除后触发。</summary>
                public static event EventHandler<StatusChangedEventArgs> StatusRemoved
                {
                    add => GameCallbackChannels.StatusRemoved.Add(value);
                    remove => GameCallbackChannels.StatusRemoved.Remove(value);
                }

                /// <summary>玩家状态机的状态实际变化后触发。</summary>
                public static event EventHandler<PlayerStateChangedEventArgs> PlayerStateChanged
                {
                    add => GameCallbackChannels.PlayerStateChanged.Add(value);
                    remove => GameCallbackChannels.PlayerStateChanged.Remove(value);
                }

                /// <summary>玩家进入死亡状态后触发。</summary>
                public static event EventHandler<PlayerEventArgs> PlayerDied
                {
                    add => GameCallbackChannels.PlayerDied.Add(value);
                    remove => GameCallbackChannels.PlayerDied.Remove(value);
                }

                /// <summary>玩家从死亡状态恢复后触发。</summary>
                public static event EventHandler<PlayerEventArgs> PlayerRevived
                {
                    add => GameCallbackChannels.PlayerRevived.Add(value);
                    remove => GameCallbackChannels.PlayerRevived.Remove(value);
                }

                /// <summary>敌人状态机的状态实际变化后触发。</summary>
                public static event EventHandler<EnemyStateChangedEventArgs> EnemyStateChanged
                {
                    add => GameCallbackChannels.EnemyStateChanged.Add(value);
                    remove => GameCallbackChannels.EnemyStateChanged.Remove(value);
                }

                /// <summary>敌人进入死亡状态后触发。</summary>
                public static event EventHandler<EnemyDiedEventArgs> EnemyDied
                {
                    add => GameCallbackChannels.EnemyDied.Add(value);
                    remove => GameCallbackChannels.EnemyDied.Remove(value);
                }

                // ── 插件与技能 ─────────────────────────────────────────────────────

                /// <summary>插件的获得或启用状态实际变化后触发；派发时原版重算已经完成。</summary>
                public static event EventHandler<EnhancerChangedEventArgs> EnhancerChanged
                {
                    add => GameCallbackChannels.EnhancerChanged.Add(value);
                    remove => GameCallbackChannels.EnhancerChanged.Remove(value);
                }

                /// <summary>技能的获得、启用或操作方式实际变化后触发；派发时原版技能连接重算已经完成。</summary>
                public static event EventHandler<SkillChangedEventArgs> SkillChanged
                {
                    add => GameCallbackChannels.SkillChanged.Add(value);
                    remove => GameCallbackChannels.SkillChanged.Remove(value);
                }
            }
        }
    }
}
