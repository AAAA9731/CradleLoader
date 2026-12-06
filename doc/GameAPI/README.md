# Game API

`CLAPI.Game` 是模组访问游戏本体的入口。模组拿到的就是原版对象（`PR`、`NelEnemy`、`M2Attackable`、`Map2d`、`ItemStorage`、
`NelItem`、`UiGameMenu`、`EvReader`、`ENHA.Enhancer`、`PrSkill`、`StoreManager`……），原版一行就能做的事直接调原版。
CradleLoader 只提供两样：

- 原版没有的"发生了什么"事件：全部是 `CLAPI.Game.Callbacks` 上的静态事件，负荷字段是原版对象；
- 少数原版做起来麻烦或要绕坑的静态操作（找根对象、换图、天气、插件启用、技能启用、多币种、BGM……）。

逐成员的签名和约定见 [GameAPI-Spec.csv](GameAPI-Spec.csv)。

```csharp
PR player = CLAPI.Game.World.CurrentPlayer;
if (player != null && player.isNormalState())
{
    player.cureHp(50);
}

NelItem item = CLAPI.Game.Items.Find(itemKey);
if (item != null)
{
    CLAPI.Game.Inventory.Main?.Add(item, 3, 0);
}

CLAPI.Game.Callbacks.MapChanged += (_, e) =>
{
    if (e.Current != null)
    {
        Logger.LogInfo($"进入 {e.Current.key}");
    }
};

// 原来挂在实例上的事件也是静态的，按对象自己过滤。
CLAPI.Game.Callbacks.PlayerDied += (_, e) => Logger.LogInfo("玩家倒下了");
CLAPI.Game.Callbacks.HpDamageApplied += (_, e) =>
{
    if (e.Target is NelEnemy enemy)
    {
        Logger.LogInfo($"{enemy.key} 扣了 {e.Amount}");
    }
};
```

## 静态入口

| 分组 | 内容 |
| --- | --- |
| `Input` | 按游戏动作查询按键（跟随改键）、方向 |
| `Assets` | 资源是否就绪（`IsReady`）、就绪后执行（`WhenReady`） |
| `Localization` | 当前语言 |
| `World` | 当前玩家和地图、换图、天气、昼夜、危险度、黑暗区域开关 |
| `Items` | 按键名取物品定义 |
| `Inventory` | 主物品栏（其余容器直接取原版 `IMNG`） |
| `Menu` | 游戏菜单是否打开、当前菜单、请求打开、添加自定义分类 |
| `Events` | 启动事件、切换事件 |
| `Quests` | 任务追踪器、按键名取任务、进度、移除 |
| `Economy` | 多币种余额、加钱、扣钱 |
| `Audio`、`Audio.Bgm` | 播放音效；背景音乐 |
| `Enhancers` | 按键名取插件、槽位、获得/移除/启用 |
| `Skills` | 按键名取技能、获得/移除/启用/操作方式 |
| `Progress` | 剧情进度、具名旗标、具名计数器、剧情标记 |
| `Save` | 请求原版自动存档（模组自己的存档数据走 `CLAPI.Save`） |
| `Stores` | 按键名取商店 |
| `Callbacks` | 53 个静态事件 |

## 规则

- **做不到返回 `false` / `null`**：世界还没建好（标题画面、读档中）、原版拒绝时，操作返回 `false` 或 `null`，查询返回空值或零值。
- **参数错抛 `ArgumentException`**：改动类操作的空键名、本版本没有的地图、未定义的枚举值、负数量等（含 `ArgumentNullException`、`ArgumentOutOfRangeException`）。
  按键名查询（`Items.Find`、`Quests.Find`、`Skills.Find`、`Enhancers.Find`、`Stores.Find`）把空键名当作找不到，返回 `null`。
- **原版异常原样抛出**：CradleLoader 不拦截、不吞掉原版代码抛的异常。
- **对象有效性自己判断**：没有 `IsValid`，也没有失效异常。Unity 对象（`M2Mover` 一族）被销毁后 `== null` 为真；
  角色对象由原版对象池复用，`Map2d` 重新打开时也是同一个对象，所以跨地图持有原版对象时，订阅 `MapChanged` / `MapClosed` / `WorldEnded` 自己清理。
- **两个游戏版本**：CradleLoader 按游戏版本各编译一份，两份的公开签名完全一致。原版类型的成员在两个版本里可能不同，
  模组直接引用游戏程序集；一个 `.cmod` 只对应一个游戏版本（About.xml 的 `<GameVersion>`），要支持两个版本就各打一个包。

## 回调

- 都是 C# 静态事件（`EventHandler<T>`），`sender` 为 `null`，不会自动退订，模组卸载时自己 `-=`。
- **同步派发**：事件在原版写入的那一刻、在原版调用栈里当场调用订阅者，负荷里的原版对象此刻一定还活着。
  代价是订阅者跑在原版流程中间：不要在回调里做重活，不要在回调里再触发同一类事件；需要等原版流程跑完再做的事，自己排到下一帧。
- 每个订阅者单独 `try/catch`，异常记进错误日志，不影响其它订阅者，也不打断原版流程。
- "值变化"类事件（余额、语言、音量、天气、BGM、插件、技能、角色状态……）在原版写入方法退出时比对前后值，变了才发；
  新游戏、读档整体重建世界期间的变化不发布。
- **世界生命周期**：`WorldStarted`（`IsFromSave` 区分新游戏与读档，游戏菜单里读档也算）在存档、背包就位后发一次，
  地图随后打开：这时玩家还没进地图，`World.CurrentPlayer` 为 `null`；玩家在地图打开之后才放进地图，打开新图的那次 `MapChanged` 里也可能还是 `null`，
  要碰玩家时先判空，为 `null` 就等下一帧再试；
  `WorldEnded` 在回标题或菜单里读档、丢掉当前世界之前发，与 `WorldStarted` 成对。
- **地图**：`MapChanged` 切一次图发两次——先 (旧图, `null`) 再 (`null`, 新图)；打开那一次发生在原版切图流程中间，玩家可能还没落位。
  `MapClosed` 对任一地图（含子地图）关闭都发。
- **剧情事件**：`EventOpened` / `EventClosed` 成对，负荷是原版 `EvReader`。原版正常演完与被停止、被切换走的是同一个出口，事件负荷里不区分。
- **任务**：`QuestRemoved` 只在真的删掉进度行时发；`Quests.Remove(key, alsoFinished)` 与原版 `QuestTracker.remove` 同义——
  总是从进行中列表删，`alsoFinished` 为真时连已完成列表也删。

## 菜单

| 要做的事 | 用 |
| --- | --- |
| 游戏菜单是否打开、当前菜单 | `CLAPI.Game.Menu.IsOpen`、`CLAPI.Game.Menu.Current`（原版 `UiGameMenu`） |
| 打开游戏菜单 | `CLAPI.Game.Menu.Open()` |
| 关闭游戏菜单 | `CLAPI.Game.Menu.Current?.deactivate()` |
| 往游戏菜单里加分类 | `CLAPI.Game.Menu.AddCategory(...)` |
| 标题菜单加按钮；点下后打开窗口的按钮（取消走游戏的取消键，跟随改键与手柄，文字输入时不算） | `CLAPI.MainMenu.AddButton(...)`；`CLAPI.MainMenu.AddWindowButton(name, new MainMenuWindow(open, isOpen, onCancel))` |
| 游戏动作里的取消（跟随改键） | `CLAPI.Game.Input.WasPressed(GameInputAction.Cancel)` |

`Open` 走原版的打开流程。请求被接受后、菜单真正打开之前，`IsOpen` 为 `false`、`Current` 为 `null`，真正打开以 `Callbacks.GameMenuOpened` 为准。

## 让特效跟着原版角色

`Drawing.MapDrawTargets.Of(mover)` 把原版 `M2Mover`（含 `PR`、`NelEnemy`）接成 `IMapDrawTarget`，交给特效等按目标定位；
角色被销毁或离开当前地图后，目标报告"不可用"。
