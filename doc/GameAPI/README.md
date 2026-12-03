# Game API

`CLAPI.Game` 是模组访问游戏本体的入口。静态部分回答全局状态、发起操作、取得实例；对具体游戏对象的读写在实例上做。
逐成员的签名和约定见 [GameAPI-Spec.csv](GameAPI-Spec.csv)。

```csharp
GamePlayer player = CLAPI.Game.World.CurrentPlayer;
if (player is { IsValid: true } && player.CanAct)
{
    player.HealHp(50);
    player.SetFacing(GameFacing.Right);
}

GameItem item = CLAPI.Game.Items.Find(itemKey);
if (item != null)
{
    CLAPI.Game.Inventory.Main?.Add(item, count: 3);
}

CLAPI.Game.Callbacks.MapOpened += (_, e) => Logger.LogInfo($"进入 {e.Map.Key}");
player.Died += (_, e) => Logger.LogInfo("玩家倒下了");
```

## 静态入口

| 分组 | 内容 |
| --- | --- |
| `Loop` | 游戏帧计数、窗口焦点 |
| `Input` | 按游戏动作查询按键（跟随改键）、方向、鼠标 |
| `Assets` | 游戏资源的加载阶段 |
| `Localization` | 当前语言、切换语言 |
| `World` | 当前玩家和地图、切图、天气、昼夜、危险度、战斗次数 |
| `Items` | 按键名取物品 |
| `Inventory` | 主物品栏、贵重物品栏、强化物品栏、住宅仓库 |
| `Menu` | 游戏菜单：是否打开、当前菜单、打开菜单 |
| `Events` | 当前事件、启动事件、切换事件 |
| `Quests` | 任务 |
| `Economy` | 货币 |
| `Audio`、`Audio.Bgm` | 音效播放和音量；背景音乐 |
| `Enhancers` | 按键名取插件、插槽容量 |
| `Skills` | 按键名取技能 |
| `Progress` | 剧情进度、旗标、计数器 |
| `Save` | 自动存档 |
| `Stores` | 按键名取商店 |
| `Callbacks` | 28 个全局事件 |

## 实例

| 类型 | 何时失效 |
| --- | --- |
| `GameMap` | 地图关闭 |
| `GameCharacter` | 换图 |
| `GamePlayer`（继承 `GameCharacter`） | 新游戏、读档、回到标题 |
| `GameEnemy`（继承 `GameCharacter`） | 换图 |
| `GameStorage` | 新游戏、读档 |
| `GameQuest` | 新游戏、读档、回到标题 |
| `GameAudioPlayback` | 播放结束 |
| `GameMenu` | 菜单关闭 |
| `GameEvent` | 离开事件栈 |
| `GameItem`、`GameStore`、`GameEnhancer`、`GameSkill` | 不失效 |

## 规则

- **身份稳定**：实例有效期间，同一个游戏对象总是对应同一个实例，可以当字典键。
- **失效**：`IsValid` 回答实例是否还指向活着的游戏对象。失效后，除 `IsValid`、`Key`、`ToString` 和事件退订（`-=`）外，
  访问任何成员（包括 `+=` 订阅）都抛 `InvalidGameInstanceException`。跨帧持有实例，用之前先查 `IsValid`。
- **游戏抛出的异常**：记进错误日志并归到调用方模组，这次调用返回 `false`、`null`、`0` 等默认值。
  签名说明里写了会抛的异常（例如 `World.ChangeMap` 的 `ArgumentException`）照常抛出。
- **游戏未就绪**：在标题画面、读档中这类状态下，查询返回空值或零值，具体见各成员的约定。
- **回调**：都是 C# 事件（`EventHandler<T>`）。
  - 全局事件在 `CLAPI.Game.Callbacks` 上，`sender` 为 `null`，不会自动退订。
  - 实例事件声明在实例类型上，`sender` 是实例本身，只收这个实例自己的事件；实例失效时，挂在上面的处理函数自动摘除。
  - 事件在游戏里发生时记下，处理函数在下一个派发点（`Update` / `LateUpdate`）调用。新游戏、读档整体重建期间的变化不发布。
    一个处理函数抛异常只上报它自己，不影响其它处理函数。

## 菜单与暂停

| 要做的事 | 用 |
| --- | --- |
| 游戏菜单是否打开、当前菜单 | `CLAPI.Game.Menu.IsOpen`、`CLAPI.Game.Menu.Current` |
| 打开游戏菜单 | `CLAPI.Game.Menu.Open()`、`CLAPI.Game.Menu.TryOpen(out GameMenu menu)` |
| 关闭游戏菜单 | `GameMenu.Close()` |
| 菜单打开时是否暂停世界 | `CLAPI.GameMenu.SetWorldPause(bool)`、`CLAPI.GameMenu.PauseWorldWhileOpen` |
| 往游戏菜单里加分类 | `CLAPI.GameMenu.AddCategory(...)` |
| 标题菜单的取消键（ESC 任何时候都算，X 在文字输入时不算） | `MainMenuAPI.IsCancelInputPressed()` |
| 游戏动作里的取消（跟随改键） | `CLAPI.Game.Input.WasPressed(GameInputAction.Cancel)` |

`Open` / `TryOpen` 走原版的打开流程。请求被接受后、菜单真正打开之前，`IsOpen` 为 `false`、`Current` 为 `null`，
真正打开以 `Callbacks.GameMenuOpened` 为准；这期间对拿到的 `GameMenu` 调 `Close()` 会撤回请求。
