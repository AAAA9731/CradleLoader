using System;
using m2d;
using nel;
using CradleLoader.API;
using XX;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        /// <summary>
        /// 游戏能力层的入口：静态 API 只回答全局状态、提供入口和获取实例，具体操作交给
        /// <see cref="API.GamePlayer"/>/<see cref="API.GameCharacter"/> 等实例完成。
        /// 查询无副作用、取不到返回空值/零值、不抛异常；公开签名不出现游戏类型。
        /// </summary>
        /// <remarks>
        /// 声明为 <c>partial</c>：Enhancer 与 Skill 的静态入口各自住在
        /// <c>CLGameEnhancersAPI.cs</c> / <c>CLGameSkillsAPI.cs</c>，这样两条实现轨不必
        /// 反复改动同一个大文件。
        /// </remarks>
        public static partial class Game
        {
            /// <summary>只读查询的统一包装：取不到（游戏内部还没建好、或读取本身抛异常）就给回退值，绝不把异常漏给调用方。</summary>
            static TValue Safe<TValue>(Func<TValue> read, TValue fallback)
            {
                try
                {
                    return read();
                }
                catch (Exception)
                {
                    return fallback;
                }
            }

            /// <summary>游戏循环。</summary>
            public static class Loop
            {
                /// <summary>获取游戏自己的帧计数（非 Unity 帧数），读档/演出/暂停期间不推进。</summary>
                public static int FrameCount => Safe(static () => IN.totalframe, 0);

                /// <summary>判断游戏窗口当前是否持有输入焦点。</summary>
                public static bool HasFocus => Safe(static () => IN.application_focus, true);
            }

            /// <summary>玩家输入的只读查询：只暴露游戏动作而非虚拟键码，天然跟随改键设置，键鼠手柄同一套代码。</summary>
            public static class Input
            {
                /// <summary>获取鼠标当前的屏幕坐标（游戏的 GUI 坐标系，1280×720 基准）。</summary>
                public static GameVector2 MousePosition => Safe(static () => (GameVector2)IN.Mouse, GameVector2.Zero);

                /// <summary>获取本帧鼠标滚轮的滚动量。</summary>
                public static GameVector2 MouseWheelDelta => Safe(static () => (GameVector2)IN.MouseWheel, GameVector2.Zero);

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
                    float v = InputBinding.Value(action);

                    // 负值表示刚松开，绝对值为松开后帧数；超出 -1024 视为未初始化。
                    bool justReleased = v < 0f && v >= -1f && v > -1024f;
                    if (!justReleased)
                    {
                        return false;
                    }

                    return heldFrames <= 0 || InputBinding.LastHeldFrames(action) >= heldFrames;
                }

                /// <summary>获取当前方向输入合成的向量，X/Y 各取 -1/0/1。</summary>
                public static GameVector2 GetDirection()
                {
                    float x = (IsHeld(GameInputAction.Right) ? 1f : 0f) - (IsHeld(GameInputAction.Left) ? 1f : 0f);
                    float y = (IsHeld(GameInputAction.Down) ? 1f : 0f) - (IsHeld(GameInputAction.Up) ? 1f : 0f);
                    return new GameVector2(x, y);
                }

                /// <summary>清除指定输入动作的当前按键状态；<paramref name="onlyPressDown"/> 为真时只清"刚按下"沿，保留持续按住状态。</summary>
                public static void ClearState(string key, bool onlyPressDown = true)
                {
                    if (string.IsNullOrEmpty(key))
                    {
                        return;
                    }

                    try
                    {
                        IN.clearKeyState(key, onlyPressDown);
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, "Game.Input.ClearState");
                    }
                }
            }

            /// <summary>游戏资源的加载进度。</summary>
            public static class Assets
            {
                /// <summary>
                /// 获取 <c>MTRX</c> 内部加载阶段值，7 表示全部就绪（之前访问 <c>MTRX.OMI</c> 等会 NullReferenceException）。
                /// 刻意读字段而非 <c>MTRX.prepared</c> 属性，因为该 getter 有副作用会推进加载阶段。
                /// </summary>
                public static int LoadStage => Safe(static () => MTRX.loaded, 0);
            }

            /// <summary>游戏语言。</summary>
            public static class Localization
            {
                /// <summary>获取游戏当前使用的语言区域代码（如 <c>"_"</c>/<c>"en"</c>/<c>"zh-cn"</c>）。</summary>
                public static string CurrentLocale => Safe(static () => TX.getCurrentFamilyName(), null);

                /// <summary>获取游戏默认的语言区域代码。</summary>
                public static string DefaultLocale => Safe(static () => TX.default_family, null);

                /// <summary>切换游戏当前使用的语言。</summary>
                public static void Change(string locale)
                {
                    if (string.IsNullOrEmpty(locale))
                    {
                        return;
                    }

                    try
                    {
                        TX.changeFamily(locale);
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, "Game.Localization.Change");
                    }
                }

                /// <summary>判断指定语言是否为当前语言。</summary>
                public static bool IsCurrent(string locale)
                    => !string.IsNullOrEmpty(locale) && Safe(() => TX.familyIs(locale), false);
            }

            /// <summary>世界状态：地图、日夜、天气与危险度。</summary>
            public static class World
            {
                /// <summary>
                /// 取得当前地图实例；没有加载地图（标题画面、读档中）时为 <c>null</c>。
                /// 地图的分段查询与操作在 <see cref="API.GameMap"/> 上。
                /// </summary>
                public static GameMap CurrentMap => GameMap.Wrap(GameBinding.CurrentMap);

                /// <summary>取得当前玩家实例；玩家不在场时为 <c>null</c>。查询/操作见 <see cref="API.GamePlayer"/>。</summary>
                public static GamePlayer CurrentPlayer => GamePlayer.Wrap(GameBinding.Player);

                /// <summary>
                /// 切换到指定地图并返回新地图实例（高权限操作，触发事件/淡入淡出/存档时机不受控）。
                /// 本版本没有该地图时抛 <see cref="ArgumentException"/>。
                /// </summary>
                /// <remarks>
                /// <c>M2DBase.changeMap</c> 自己的 <c>auto_evacuate</c>（默认开）会把玩家 mover 原样
                /// 搬到新地图，但不会挪动坐标——原版正常转场（<c>M2LpMapTransferBase.executeTransfer</c>）
                /// 在找不到具体传送点时，也是靠 <c>setToDefaultPosition</c> 兜底把玩家放到新地图的
                /// <c>start</c> 标签点（没有则新地图正中）。这里补的就是这一步，不然玩家会贴在新地图上
                /// 一个跟旧地图坐标数值凑巧相同、但很可能出界或卡墙的位置——即“脱离地图”的真正原因。
                /// </remarks>
                public static GameMap ChangeMap(string mapKey)
                {
                    if (string.IsNullOrEmpty(mapKey))
                    {
                        throw new ArgumentException("Map key cannot be empty.", nameof(mapKey));
                    }

                    M2DBase m2d = SafeM2D();
                    if (m2d == null)
                    {
                        throw new InvalidOperationException("The game world has not been entered yet; there is nothing to change maps from.");
                    }

                    Map2d target;
                    try
                    {
                        target = m2d.getMapObject()?.Get(mapKey);
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, "Game.World.ChangeMap");
                        throw new InvalidOperationException($"The game refused to look up the map: {mapKey}.", ex);
                    }

                    if (target == null)
                    {
                        throw new ArgumentException($"No such map in this game version: {mapKey}.", nameof(mapKey));
                    }

                    try
                    {
                        Map2d changed = m2d.changeMap(target) ?? target;
                        GameBinding.Player?.setToDefaultPosition(no_set_camera: false, changed);
                        return GameMap.Wrap(changed);
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, "Game.World.ChangeMap");
                        throw new InvalidOperationException($"The game refused to change to the map: {mapKey}.", ex);
                    }
                }

                /// <summary>
                /// 本版本是否存在该地图，不切换、不产生任何副作用。
                /// <see cref="ChangeMap"/> 对未知地图抛 <see cref="ArgumentException"/>，调用方需要先问一句时用这个。
                /// </summary>
                public static bool ResolveMap(string mapKey)
                {
                    if (string.IsNullOrEmpty(mapKey))
                    {
                        return false;
                    }

                    try
                    {
                        return SafeM2D()?.getMapObject()?.Get(mapKey) != null;
                    }
                    catch (Exception)
                    {
                        return false;
                    }
                }

                /// <summary>判断当前是否处于夜晚状态。</summary>
                public static bool IsNight() => Night(static n => n.isNight(), false);

                /// <summary>判断当前是否正在下指定天气。可以同时有多种天气生效。</summary>
                public static bool HasWeather(GameWeather weather)
                    => Night(n => n.hasWeather((WeatherItem.WEATHER)(uint)weather), false);

                /// <summary>
                /// 强制设置指定天气并返回是否成功；走游戏的"临时天气"通道，因为直接改写基础天气会在下次日夜推进时被抹掉。
                /// 非本版本枚举值直接返回 <c>false</c> 且不碰游戏状态，<see cref="GameWeather.Normal"/> 按“清除天气”处理，
                /// 其余按 <c>WeatherChangedCallbackData.Has</c> 约定的位掩码写入并回读确认生效。
                /// </summary>
                public static bool SetWeather(GameWeather weather)
                {
                    if (!Enum.IsDefined(typeof(GameWeather), weather))
                    {
                        return false;
                    }

                    if (weather == GameWeather.Normal)
                    {
                        return NightAct("SetWeather", n =>
                        {
                            n.initTemporaryWeather(TemporaryWeatherFlagKey, -1);
                            n.clearWeather();
                        });
                    }

                    int weatherMask = 1 << (int)weather;
                    return NightAct("SetWeather", n => n.initTemporaryWeather(TemporaryWeatherFlagKey, weatherMask))
                        && HasWeather(weather);
                }

                /// <summary>获取当前危险等级：算敌人强度用的 0–10 浮点尺度，非玩家状态页显示值（那个用 <see cref="GetDangerMeter"/>）。</summary>
                public static float DangerLevel => Night(static n => n.getDangerLevel(), 0f);

                /// <summary>
                /// 获取当前危险度计数值，也就是玩家在状态页/传送确认框上看到的那个数。
                /// <paramref name="real"/> 为真时不含手动附加值。
                /// </summary>
                public static int GetDangerMeter(bool real = true, bool raw = false)
                    => Night(n => n.getDangerMeterVal(real, raw), 0);

                /// <summary>获取或设置手动附加的危险度（0–45，游戏内部会截断）；基础危险度无法从外部安全改写。</summary>
                public static int DangerBonus
                {
                    get => Night(static n => n.getDangerAddedVal(), 0);
                    set
                    {
                        if (value >= 0)
                        {
                            NightAct("DangerBonus", n => n.setAdditionalDangerLevelManual(value));
                        }
                    }
                }

                /// <summary>清除当前天气效果。</summary>
                public static void ClearWeather() => NightAct("ClearWeather", static n => n.clearWeather());

                /// <summary>随机重新选择当前天气。</summary>
                public static void ShuffleWeather() => NightAct("ShuffleWeather", static n => n.weatherShuffle());

                /// <summary>设置夜晚系统记录的战斗次数。危险度的推进会参考它。</summary>
                public static int BattleCount
                {
                    set => NightAct("BattleCount", n => n.setBattleCount(value));
                }

                /// <summary>CradleLoader 设置临时天气时使用的旗标 key，避免和游戏自己的临时天气互相顶掉。</summary>
                const string TemporaryWeatherFlagKey = "cl_weather";

                static TValue Night<TValue>(Func<NightController, TValue> read, TValue fallback)
                {
                    NightController night = GameBinding.Night;
                    if (night == null)
                    {
                        return fallback;
                    }

                    try
                    {
                        return read(night);
                    }
                    catch (Exception)
                    {
                        return fallback;
                    }
                }

                /// <summary>对日夜控制器的写操作的统一包装；控制器缺席或调用抛异常时返回 <c>false</c>，不把异常漏给调用方。</summary>
                static bool NightAct(string what, Action<NightController> act)
                {
                    NightController night = GameBinding.Night;
                    if (night == null)
                    {
                        return false;
                    }

                    try
                    {
                        act(night);
                        return true;
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, $"Game.World.{what}");
                        return false;
                    }
                }

                static M2DBase SafeM2D() => Safe(static () => M2DBase.Instance, null);
            }

            /// <summary>物品定义的查询入口。</summary>
            public static class Items
            {
                /// <summary>按物品键名取得 <see cref="API.GameItem"/> 实例；本版本没有这个物品时返回 <c>null</c>。</summary>
                public static GameItem Resolve(string itemKey) => GameItem.Resolve(itemKey);
            }

            /// <summary>四个物品存储容器。玩家不在场或存档还没读进来时都为 <c>null</c>。</summary>
            public static class Inventory
            {
                /// <summary>取得主物品栏的 <see cref="API.GameStorage"/> 实例。</summary>
                public static GameStorage Main => GameStorage.Wrap(GameBinding.Inventory);

                /// <summary>取得贵重物品栏的 <see cref="API.GameStorage"/> 实例。</summary>
                public static GameStorage Precious => GameStorage.Wrap(GameBinding.PreciousStorage);

                /// <summary>取得强化物品栏的 <see cref="API.GameStorage"/> 实例。</summary>
                public static GameStorage Enhancer => GameStorage.Wrap(GameBinding.EnhancerStorage);

                /// <summary>取得住宅仓库的 <see cref="API.GameStorage"/> 实例。</summary>
                public static GameStorage House => GameStorage.Wrap(GameBinding.HouseStorage);
            }

            /// <summary>
            /// 游戏内 ESC 菜单：查询、打开、关闭都归这里，"菜单打开时是否暂停世界"的策略和菜单分类注册归 <see cref="CradleLoader.GameMenuAPI"/>。
            /// <see cref="Open"/>/<see cref="TryOpen"/> 走原版 <c>menu_open</c> 正常请求流程，不直接调用 <c>UiGameMenu.activate()</c>。
            /// </summary>
            public static class Menu
            {
                /// <summary>菜单当前是否真正激活；只回答真实状态，待处理的打开请求不算已打开。</summary>
                public static bool IsOpen => Safe(static () => GameBinding.Menu?.isActive() ?? false, false);

                /// <summary>取得当前游戏菜单实例；只在菜单真正激活后才非空，待处理请求期间返回 <c>null</c>。</summary>
                public static GameMenu Current => Safe(
                    static () =>
                    {
                        nel.gm.UiGameMenu native = GameBinding.Menu;
                        return native != null && native.isActive() ? API.GameMenu.Wrap(native) : null;
                    },
                    null);

                /// <summary>
                /// 打开游戏菜单并返回代表这次请求的实例。菜单已经打开时直接返回当前实例，不重复请求；
                /// 请求被接受但菜单尚未激活时，返回的实例 <see cref="API.GameMenu.IsValid"/> 为真但
                /// <see cref="IsOpen"/>/<see cref="Current"/> 仍不认它，实际打开以
                /// <see cref="Callbacks.GameMenuOpened"/> 事件为准。
                /// </summary>
                /// <exception cref="InvalidOperationException">世界未就绪，或原版状态拒绝了这次请求。</exception>
                public static GameMenu Open()
                {
                    if (TryRequestOpen(out GameMenu menu, out string failureReason))
                    {
                        return menu;
                    }

                    throw new InvalidOperationException(failureReason ?? "The game refused to open the menu.");
                }

                /// <summary>
                /// <see cref="Open"/> 的非抛异常版本：请求被接受（含"已经打开"和"已有请求待处理"）返回
                /// <c>true</c> 并给出实例；世界未就绪或原版状态拒绝时返回 <c>false</c> 且 <paramref name="menu"/> 为 <c>null</c>。
                /// </summary>
                public static bool TryOpen(out GameMenu menu) => TryRequestOpen(out menu, out _);

                static bool TryRequestOpen(out GameMenu menu, out string failureReason)
                {
                    try
                    {
                        nel.NelM2DBase m2d = GameBinding.NelM2D;
                        if (m2d == null || m2d.GM == null || m2d.curMap == null || m2d.PlayerNoel == null)
                        {
                            menu = null;
                            failureReason = "The game menu is not ready.";
                            return false;
                        }

                        if (m2d.GM.isActive())
                        {
                            // 已经打开：返回当前实例,不重复请求。
                            menu = API.GameMenu.Wrap(m2d.GM);
                            failureReason = null;
                            return true;
                        }

                        if (m2d.menu_open_ == nel.NelM2DBase.MENU_OPEN.OPEN)
                        {
                            // 同一帧内已有请求在排队(比如被重复调用),复用同一个待处理包装器。
                            menu = API.GameMenu.WrapForPendingRequest(m2d.GM);
                            failureReason = null;
                            return true;
                        }

                        if (!CanRequestNormalMenu(m2d))
                        {
                            menu = null;
                            failureReason = "The current game state does not allow the ESC menu.";
                            return false;
                        }

                        m2d.menu_open = nel.NelM2DBase.MENU_OPEN.OPEN;
                        if (m2d.menu_open_ != nel.NelM2DBase.MENU_OPEN.OPEN)
                        {
                            menu = null;
                            failureReason = "The game rejected the ESC menu request.";
                            return false;
                        }

                        menu = API.GameMenu.WrapForPendingRequest(m2d.GM);
                        failureReason = null;
                        return true;
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, "Game.Menu.Open");
                        menu = null;
                        failureReason = "The game refused to open the menu.";
                        return false;
                    }
                }

                static bool CanRequestNormalMenu(nel.NelM2DBase m2d)
                    => m2d.can_open_gamemenu
                       && m2d.pre_map_active
                       && !m2d.transferring_game_stopping
                       && !m2d.Freezer.isPausing()
                       && !m2d.GM.isActive();
            }

            /// <summary>剧情事件。</summary>
            public static class Events
            {
                /// <summary>取得当前正在执行的 <see cref="API.GameEvent"/> 实例；没有事件在跑时为 <c>null</c>。</summary>
                public static GameEvent Current => GameEventRuntime.Current;

                /// <summary>
                /// 把指定事件排进事件栈，返回它的 <see cref="API.GameEvent"/> 实例。实例从排队那一刻起就有效，
                /// 事件之后真正开始运行时，订阅在它上面的回调仍然送达。控制操作（读写内容、跳过设置等）只在事件真正运行时可用，
                /// 排队中调用会抛异常或返回默认值；排队中调用 <c>Stop</c> 则把它移出队列，并发出 <c>Closed</c>（<c>completed</c> 为假）。
                /// 若当前没有事件在跑，它会立刻开始，返回前可能已经结束，此时返回的实例已经失效。
                /// </summary>
                public static GameEvent Start(string eventKey)
                {
                    if (string.IsNullOrEmpty(eventKey))
                    {
                        throw new ArgumentException("Event key cannot be empty.", nameof(eventKey));
                    }

                    try
                    {
                        if (evt.EV.stack(eventKey, 0, -1, null, null) == null)
                        {
                            throw new InvalidOperationException("The event was not added to the event stack.");
                        }
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, "Game.Events.Start");
                        throw new InvalidOperationException($"The game refused to start the event: {eventKey}.", ex);
                    }

                    return GameEvent.Wrap(eventKey);
                }

                /// <summary>切换到指定事件，返回新的 <see cref="API.GameEvent"/> 实例。</summary>
                public static GameEvent Change(string eventKey)
                {
                    if (string.IsNullOrEmpty(eventKey))
                    {
                        throw new ArgumentException("Event key cannot be empty.", nameof(eventKey));
                    }

                    try
                    {
                        bool hadActiveEvent = evt.EV.isActive(true);
                        if (evt.EV.stack(eventKey, 0, 0, null, null) == null)
                        {
                            throw new InvalidOperationException("The event was not added to the event stack.");
                        }

                        if (hadActiveEvent)
                        {
                            if (!evt.EV.evEnd(false))
                            {
                                throw new InvalidOperationException("The current event refused to close.");
                            }

                            evt.EV.evStart();
                        }
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, "Game.Events.Change");
                        throw new InvalidOperationException($"The game refused to change to the event: {eventKey}.", ex);
                    }

                    return GameEvent.Wrap(eventKey);
                }
            }

            /// <summary>任务。</summary>
            public static class Quests
            {
                /// <summary>按任务键名取得 <see cref="API.GameQuest"/> 实例；本版本没有这个任务时返回 <c>null</c>。</summary>
                public static GameQuest Get(string questKey) => GameQuest.Resolve(questKey);

                /// <summary>
                /// 获取当前任务列表表头（当前重点任务）的进度，即 <see cref="API.GameQuestProgress"/>；其中 <c>Quest</c> 是对应的任务实例。
                /// 追踪列表为空时为 <c>null</c>。
                /// </summary>
                public static GameQuestProgress Head
                {
                    get
                    {
                        QuestTracker tracker = GameBinding.Quests;
                        if (tracker == null)
                        {
                            return null;
                        }

                        try
                        {
                            QuestTracker.QuestProgress head = tracker.getHeadQuest();
                            string key = head?.Q?.key;
                            if (string.IsNullOrEmpty(key))
                            {
                                return null;
                            }

                            return GameQuest.Wrap(key)?.GetProgress();
                        }
                        catch (Exception)
                        {
                            return null;
                        }
                    }
                }
            }

            /// <summary>
            /// 金钱。<c>Add</c> 与 <c>Spend</c> 刻意分开而不是一个带正负号的方法：
            /// "付不起"是调用方必须处理的正常分支，不是一次失败。
            /// </summary>
            public static class Economy
            {
                /// <summary>获取单种货币在游戏中的最大持有量。</summary>
                public static uint MaxAmount => Safe(static () => CoinStorage.MAX_COUNT, 0u);

                /// <summary>获取指定货币的当前持有量。</summary>
                public static uint GetAmount(GameCurrency currency)
                    => Safe(() => (uint)CoinStorage.getCount((CoinStorage.CTYPE)(int)currency), 0u);

                /// <summary>增加指定货币并返回变动后的余额。<paramref name="amount"/> 非正时不做任何事。</summary>
                public static uint Add(GameCurrency currency, int amount)
                {
                    if (amount <= 0)
                    {
                        return GetAmount(currency);
                    }

                    try
                    {
                        CoinStorage.addCount(amount, (CoinStorage.CTYPE)(int)currency);
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, "Game.Economy.Add");
                    }

                    return GetAmount(currency);
                }

                /// <summary>扣除指定货币并返回是否成功；余额不足时一分不扣并返回 <c>false</c>，避免部分扣款无法回滚。</summary>
                public static bool Spend(GameCurrency currency, int amount)
                {
                    if (amount <= 0)
                    {
                        return false;
                    }

                    if (GetAmount(currency) < (uint)amount)
                    {
                        return false;
                    }

                    try
                    {
                        CoinStorage.reduceCount(amount, (CoinStorage.CTYPE)(int)currency);
                        return true;
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, "Game.Economy.Spend");
                        return false;
                    }
                }
            }

            /// <summary>音效与音量。背景音乐在 <see cref="Bgm"/>。</summary>
            public static class Audio
            {
                /// <summary>判断音频系统是否已经初始化完成。</summary>
                public static bool IsReady => Safe(static () => SND.loaded, false);

                /// <summary>获取或设置音效音量。</summary>
                public static int SfxVolume
                {
                    get => Safe(static () => SND.volume, 0);
                    set => WriteVolume(GameVolumeChannel.Sfx, value, static v => SND.volume = v);
                }

                /// <summary>获取或设置语音音量。</summary>
                public static int VoiceVolume
                {
                    get => Safe(static () => SND.voice_volume, 0);
                    set => WriteVolume(GameVolumeChannel.Voice, value, static v => SND.voice_volume = v);
                }

                /// <summary>获取或设置背景音乐音量。</summary>
                public static int BgmVolume
                {
                    get => Safe(static () => SND.bgm_volume, 0);
                    set => WriteVolume(GameVolumeChannel.Bgm, value, static v => SND.bgm_volume = v);
                }

                /// <summary>获取或设置主音量。</summary>
                public static int MasterVolume
                {
                    get => Safe(static () => SND.master_volume, 0);
                    set => WriteVolume(GameVolumeChannel.Master, value, static v => SND.master_volume = v);
                }

                /// <summary>播放指定音效并返回可控制的实例；播放失败或并发音效已达上限时返回 <c>null</c>。</summary>
                public static GameAudioPlayback Play(string cue, bool loop = false)
                    => GameAudioRuntime.Play(cue, loop);

                /// <summary>背景音乐。</summary>
                public static class Bgm
                {
                    /// <summary>加载指定背景音乐资源。<paramref name="timing"/> 是它所属的音频 sheet。</summary>
                    public static void Load(string timing, string cue)
                    {
                        if (string.IsNullOrEmpty(cue))
                        {
                            return;
                        }

                        Guard("Load", () => BGM.load(timing, cue, true));
                    }

                    /// <summary>开始播放已加载的背景音乐。</summary>
                    public static void Play() => Guard("Play", static () => BGM.play(0f));

                    /// <summary>停止当前背景音乐。</summary>
                    public static void Stop() => Guard("Stop", static () => BGM.stop(false, true));

                    /// <summary>让当前背景音乐渐入播放。</summary>
                    public static void FadeIn(float seconds) => Guard("FadeIn", () => BGM.fadein(100f, ToFrames(seconds)));

                    /// <summary>让当前背景音乐渐出停止。</summary>
                    public static void FadeOut(float seconds) => Guard("FadeOut", () => BGM.fadeout(0f, ToFrames(seconds), true));

                    /// <summary>把当前背景音乐替换为指定曲目；<paramref name="immediate"/> 为真时不做淡入淡出，直接切换。</summary>
                    public static void Replace(string timing, string cue, bool immediate = false)
                    {
                        if (string.IsNullOrEmpty(cue))
                        {
                            return;
                        }

                        Guard("Replace", () =>
                        {
                            BGM.load(timing, cue, true);
                            float fade = immediate ? 0f : DefaultFadeFrames;
                            BGM.replace(fade, fade, true, true);
                        });
                    }

                    /// <summary>判断背景音乐当前是否正在播放。</summary>
                    public static bool IsPlaying() => Safe(static () => BGM.isFrontPlaying(), false);

                    /// <summary>获取当前前台背景音乐的曲目信息；没有曲目时为 <c>null</c>。</summary>
                    public static GameBgmTrack CurrentTrack => Safe(
                        static () =>
                        {
                            BGM.getFrontBgm(out string timing, out string cue);
                            return string.IsNullOrEmpty(cue) ? null : new GameBgmTrack(timing, cue);
                        },
                        null);

                    /// <summary>不指定时长时的淡入淡出帧数（2 秒）。</summary>
                    const float DefaultFadeFrames = 120f;

                    /// <summary>游戏的淡入淡出参数以帧计（60 帧 = 1 秒）；公开签名用秒，在这里换算一次。</summary>
                    static float ToFrames(float seconds) => seconds <= 0f ? 0f : seconds * 60f;

                    static void Guard(string what, Action action)
                    {
                        try
                        {
                            action();
                        }
                        catch (Exception ex)
                        {
                            Errors.Report(ex, $"Game.Audio.Bgm.{what}");
                        }
                    }
                }

                static void WriteVolume(GameVolumeChannel channel, int value, Action<int> write)
                {
                    try
                    {
                        write(value);
                    }
                    catch (Exception ex)
                    {
                        Errors.Report(ex, $"Game.Audio.{channel}Volume");
                    }
                }
            }

            /// <summary>
            /// 全局静态事件，用 <c>+=</c> 订阅、<c>-=</c> 退订；处理函数的 sender 恒为 <c>null</c>。实例事件声明在对应的实例类型上。
            /// 事件在游戏里发生的那一刻由补丁记下（不是每帧比对状态），处理函数延迟到 CradleLoader 的下一个派发点（Update/LateUpdate）调用，
            /// 以派发那一刻的订阅者为准；单个处理函数抛出的异常会被单独上报，不影响其它处理函数。
            /// 新游戏/读档整体重建世界期间的状态变化（余额、天气、插件、技能等）不发布：存档里的初值不算一次变化。
            /// 静态事件不会自动退订，模组卸载时需自己 <c>-=</c>。
            /// </summary>
            public static class Callbacks
            {
                /// <summary>游戏场景完成初始化后触发。</summary>
                public static event EventHandler<GameSceneStartedCallbackData> GameSceneStarted
                {
                    add => GameCallbackChannels.GameSceneStarted.Add(value);
                    remove => GameCallbackChannels.GameSceneStarted.Remove(value);
                }

                /// <summary>新游戏初始化完成后触发。</summary>
                public static event EventHandler<NewGameStartedCallbackData> NewGameStarted
                {
                    add => GameCallbackChannels.NewGameStarted.Add(value);
                    remove => GameCallbackChannels.NewGameStarted.Remove(value);
                }

                /// <summary>存档成功读取并应用后触发。</summary>
                public static event EventHandler<SaveLoadedCallbackData> SaveLoaded
                {
                    add => GameCallbackChannels.SaveLoaded.Add(value);
                    remove => GameCallbackChannels.SaveLoaded.Remove(value);
                }

                /// <summary>存档读取失败后触发。</summary>
                public static event EventHandler<SaveFailedCallbackData> SaveFailed
                {
                    add => GameCallbackChannels.SaveFailed.Add(value);
                    remove => GameCallbackChannels.SaveFailed.Remove(value);
                }

                /// <summary>存档数据在内存序列化后触发。</summary>
                public static event EventHandler<SaveSerializedCallbackData> SaveSerialized
                {
                    add => GameCallbackChannels.SaveSerialized.Add(value);
                    remove => GameCallbackChannels.SaveSerialized.Remove(value);
                }

                /// <summary>存档文件写入完成后触发。</summary>
                public static event EventHandler<SaveWrittenCallbackData> SaveWritten
                {
                    add => GameCallbackChannels.SaveWritten.Add(value);
                    remove => GameCallbackChannels.SaveWritten.Remove(value);
                }

                /// <summary>自动保存流程结束后触发。</summary>
                public static event EventHandler<AutoSaveCompletedCallbackData> AutoSaveCompleted
                {
                    add => GameCallbackChannels.AutoSaveCompleted.Add(value);
                    remove => GameCallbackChannels.AutoSaveCompleted.Remove(value);
                }

                /// <summary>游戏语言切换完成后触发。</summary>
                public static event EventHandler<LocaleChangedCallbackData> LocaleChanged
                {
                    add => GameCallbackChannels.LocaleChanged.Add(value);
                    remove => GameCallbackChannels.LocaleChanged.Remove(value);
                }

                /// <summary>任一指定输入动作被按下后触发。</summary>
                public static event EventHandler<ActionPressedCallbackData> ActionPressed
                {
                    add => GameCallbackChannels.ActionPressed.Add(value);
                    remove => GameCallbackChannels.ActionPressed.Remove(value);
                }

                /// <summary>任一指定输入动作被释放后触发。</summary>
                public static event EventHandler<ActionReleasedCallbackData> ActionReleased
                {
                    add => GameCallbackChannels.ActionReleased.Add(value);
                    remove => GameCallbackChannels.ActionReleased.Remove(value);
                }

                /// <summary>
                /// 当前地图变了之后触发。游戏切图分两步：先关旧图（当前地图变成"没有"，<see cref="MapChangedCallbackData.Current"/> 为 <c>null</c>），
                /// 再打开新图（<see cref="MapChangedCallbackData.PreviousKey"/> 为 <c>null</c>），所以切一次图会收到两次。回标题时只有关图那一次。
                /// </summary>
                public static event EventHandler<MapChangedCallbackData> MapChanged
                {
                    add => GameCallbackChannels.MapChanged.Add(value);
                    remove => GameCallbackChannels.MapChanged.Remove(value);
                }

                /// <summary>一张地图作为当前地图打开完成后触发，可取得刚打开的 <see cref="GameMap"/> 实例；派发时游戏的切图流程（含玩家落位）已经跑完。</summary>
                public static event EventHandler<MapOpenedCallbackData> MapOpened
                {
                    add => GameCallbackChannels.MapOpened.Add(value);
                    remove => GameCallbackChannels.MapOpened.Remove(value);
                }

                /// <summary>昼夜状态发生变化后触发。</summary>
                public static event EventHandler<DayNightChangedCallbackData> DayNightChanged
                {
                    add => GameCallbackChannels.DayNightChanged.Add(value);
                    remove => GameCallbackChannels.DayNightChanged.Remove(value);
                }

                /// <summary>夜晚等级发生变化后触发。</summary>
                public static event EventHandler<NightLevelChangedCallbackData> NightLevelChanged
                {
                    add => GameCallbackChannels.NightLevelChanged.Add(value);
                    remove => GameCallbackChannels.NightLevelChanged.Remove(value);
                }

                /// <summary>危险度发生变化后触发。</summary>
                public static event EventHandler<DangerLevelChangedCallbackData> DangerLevelChanged
                {
                    add => GameCallbackChannels.DangerLevelChanged.Add(value);
                    remove => GameCallbackChannels.DangerLevelChanged.Remove(value);
                }

                /// <summary>当前天气组合发生变化后触发。</summary>
                public static event EventHandler<WeatherChangedCallbackData> WeatherChanged
                {
                    add => GameCallbackChannels.WeatherChanged.Add(value);
                    remove => GameCallbackChannels.WeatherChanged.Remove(value);
                }

                /// <summary>任一事件成功打开后触发，可取得刚打开的 <see cref="GameEvent"/> 实例。</summary>
                public static event EventHandler<EventOpenedCallbackData> EventOpened
                {
                    add => GameCallbackChannels.EventOpened.Add(value);
                    remove => GameCallbackChannels.EventOpened.Remove(value);
                }

                /// <summary>任一新物品被记录为已获得后触发。</summary>
                public static event EventHandler<ItemObtainedCallbackData> ItemObtained
                {
                    add => GameCallbackChannels.ItemObtained.Add(value);
                    remove => GameCallbackChannels.ItemObtained.Remove(value);
                }

                /// <summary>地图上生成掉落物后触发。</summary>
                public static event EventHandler<DropCreatedCallbackData> DropCreated
                {
                    add => GameCallbackChannels.DropCreated.Add(value);
                    remove => GameCallbackChannels.DropCreated.Remove(value);
                }

                /// <summary>任一货币余额实际变化后触发。</summary>
                public static event EventHandler<MoneyChangedCallbackData> MoneyChanged
                {
                    add => GameCallbackChannels.MoneyChanged.Add(value);
                    remove => GameCallbackChannels.MoneyChanged.Remove(value);
                }

                /// <summary>任务首次进入追踪列表后触发，可取得新的 <see cref="GameQuest"/> 实例。</summary>
                public static event EventHandler<QuestChangedCallbackData> QuestStarted
                {
                    add => GameCallbackChannels.QuestStarted.Add(value);
                    remove => GameCallbackChannels.QuestStarted.Remove(value);
                }

                /// <summary>重点追踪任务发生变化后触发。</summary>
                public static event EventHandler<FocusedQuestChangedCallbackData> FocusedQuestChanged
                {
                    add => GameCallbackChannels.FocusedQuestChanged.Add(value);
                    remove => GameCallbackChannels.FocusedQuestChanged.Remove(value);
                }

                /// <summary>剧情旗标值实际变化后触发。</summary>
                public static event EventHandler<StoryFlagChangedCallbackData> StoryFlagChanged
                {
                    add => GameCallbackChannels.StoryFlagChanged.Add(value);
                    remove => GameCallbackChannels.StoryFlagChanged.Remove(value);
                }

                /// <summary>游戏菜单打开完成后触发，可取得新的 <see cref="GameMenu"/> 实例。</summary>
                public static event EventHandler<GameMenuOpenedCallbackData> GameMenuOpened
                {
                    add => GameCallbackChannels.GameMenuOpened.Add(value);
                    remove => GameCallbackChannels.GameMenuOpened.Remove(value);
                }

                /// <summary>当前背景音乐曲目发生变化后触发。</summary>
                public static event EventHandler<MusicChangedCallbackData> MusicChanged
                {
                    add => GameCallbackChannels.MusicChanged.Add(value);
                    remove => GameCallbackChannels.MusicChanged.Remove(value);
                }

                /// <summary>背景音乐播放/停止状态变化后触发。播放状态由 CRI 播放器自己推进、没有托管层写入点，在原版每帧的 BGM 更新里读取。</summary>
                public static event EventHandler<MusicPlaybackChangedCallbackData> MusicPlaybackChanged
                {
                    add => GameCallbackChannels.MusicPlaybackChanged.Add(value);
                    remove => GameCallbackChannels.MusicPlaybackChanged.Remove(value);
                }

                /// <summary>任一音效成功开始播放后触发，负荷带 <see cref="GameAudioPlayback"/> 实例。</summary>
                public static event EventHandler<SoundPlayedCallbackData> SoundPlayed
                {
                    add => GameCallbackChannels.SoundPlayed.Add(value);
                    remove => GameCallbackChannels.SoundPlayed.Remove(value);
                }

                /// <summary>任一音量通道数值发生变化后触发。</summary>
                public static event EventHandler<VolumeChangedCallbackData> VolumeChanged
                {
                    add => GameCallbackChannels.VolumeChanged.Add(value);
                    remove => GameCallbackChannels.VolumeChanged.Remove(value);
                }
            }
        }
    }
}
