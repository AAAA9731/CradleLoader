# AI 行为框架

CradleLoader.AI 用行为树驱动敌人和 NPC：挂到原版敌人、原版 NPC 或模组自建的 NPC 上，生成新 NPC，替换原版敌人和 NPC 的行为，并管理阵营。

阵营和己方魔物见 [Factions.md](Factions.md)，替换原版行为见 [Replace.md](Replace.md)。

## 行为文件（.cai）

### 来源和加载顺序

| 来源 | 位置 |
| --- | --- |
| 内置 | 加载器程序集里嵌入的 `AI/Defaults/*.cai`，目前只有 `cl.helper_combat` |
| 配置目录 | `BepInEx/config/CradleLoader/AI/trees/` 下的 `.cai`，含子目录 |
| 模组 | 模组程序集里的嵌入资源，资源名以 `.cai` 结尾。CradleToolkit 里是 `AI Behavior (.cai)` 项 |

按内置、配置目录、模组的顺序登记。行为 id 只能登记一次：后面来源的同名 id 报错并跳过。同一个模组程序集里重复的 id，后者覆盖前者。配置目录里每个文件各算一个来源：两个文件用同一个 id 时，后加载的报错跳过；用 `ai reload` 重读同一个文件时，它原来登记的行为被替换。

`.cai` 启动时各读一次。改了配置目录里的文件，在控制台敲 `ai reload` 重读全部，或敲 `ai reload 文件名` 只重读这一个（文件名也可以写相对 trees 目录的路径），引用它的 SubTree 跟着更新，不用重启游戏。模组 dll 里内置的 `.cai` 改了仍要重启。调试页的 Reload 只用内存中的版本重建运行时。加载完成后检查 SubTree 引用：引用的行为不存在，或引用绕回自己，都报错。

### 文件格式

```json
{
  "format": "cl.ai.behavior",
  "version": 1,
  "id": "mymod.chase",
  "mainTree": "main",
  "imports": [],
  "behaviorAttributes": {
    "speed": { "type": "number", "default": 0.08 },
    "attackRange": { "type": "number", "default": 1.2 },
    "damage": { "type": "integer", "default": 10 }
  },
  "trees": [
    {
      "id": "main",
      "root": "root",
      "nodes": [
        { "id": "root", "type": "ReactiveSequence", "ports": {}, "children": ["has_target", "face", "combat"] },
        { "id": "has_target", "type": "HasTarget", "ports": {}, "children": [] },
        { "id": "face", "type": "FaceTarget", "ports": {}, "children": [] },
        { "id": "combat", "type": "Fallback", "ports": {}, "children": ["attack", "approach"] },
        { "id": "attack", "type": "Sequence", "ports": {}, "children": ["in_range", "hit"] },
        { "id": "in_range", "type": "TargetInRange", "ports": { "range": "{behavior.attackRange}" }, "children": [] },
        { "id": "hit", "type": "AttackTarget", "ports": { "range": "{behavior.attackRange}", "damage": "{behavior.damage}", "cooldown": 0.6 }, "children": [] },
        { "id": "approach", "type": "MoveToTarget", "ports": { "speed": "{behavior.speed}", "stopDistance": "{behavior.attackRange}" }, "children": [] }
      ]
    }
  ]
}
```

- `format` 固定为 `"cl.ai.behavior"`，`version` 为 `1`。
- `id` 是行为 id，非空。其它行为的 SubTree 用它引用。
- `mainTree` 是主树的 id，默认 `"main"`。
- `imports` 必须是空数组。引用其它行为用 `SubTree`。
- `behaviorAttributes` 是参数表（键名就叫这个，不随代码改名）。每项的 `type` 为 `string`、`boolean`、`integer` 或 `number`，`default` 必须与 `type` 相符。
- `trees` 是树的数组，每棵有 `id`、`root` 和 `nodes`。节点有 `id`、`type`、`ports`（对象）和 `children`（子节点 id 数组），`name`、`description` 可省。
- `editor`、`extensions` 是编辑器的布局和扩展数据，只影响编辑器画布。

规则：

- 节点 id 在整个文件里唯一。除根以外，每个节点恰有一个父节点；所有节点都能从根到达；不能成环。
- 装饰节点恰有一个子节点。动作、条件和 SubTree 没有子节点。
- 节点目录里标为必填的端口必须写；写了目录里没有的端口会报错。
- 端口值是声明类型的字面量，或 `"{behavior.参数名}"` 形式的绑定（适用范围见「限制」）。
- `AttachBehavior` 传入的参数覆盖 `default`，类型不符时挂接失败。

`cl.helper_combat`（`AI/Defaults/helper_combat.cai`）是同样结构的完整例子，还用到了原版节点。CradleToolkit 的 VS 编辑器（`AI Behavior (.cai)` 项）以节点图编辑这些文件。

## 节点

| 类别 | 节点 | 作用 |
| --- | --- | --- |
| 组合 | `Sequence` | 依次执行子节点；全部成功才成功，遇到失败即失败 |
| 组合 | `Fallback` | 依次执行，直到一个成功；全部失败才失败 |
| 组合 | `ReactiveSequence` | 同 `Sequence`，但每次从第一个子节点重新判断；前面的子节点失败或运行中，会中止后面正在运行的子节点 |
| 组合 | `ReactiveFallback` | 同 `Fallback`，每次从第一个子节点重新判断 |
| 组合 | `Parallel` | 同时执行未结束的子节点；`successPolicy`、`failurePolicy` 决定何时结束（默认 SucceedOnAll、FailOnOne） |
| 组合 | `WeightedSelector` | 每次按 `weights` 随机选一个子节点，执行到结束 |
| 组合 | `SubTree` | 运行另一个行为的主树，`behavior` 填它的 id |
| 装饰 | `Inverter` | 翻转子节点的成功与失败 |
| 装饰 | `Succeeder` | 把子节点的失败变成成功 |
| 装饰 | `Cooldown` | 子节点结束后，`seconds` 秒内直接失败 |
| 装饰 | `Timeout` | 子节点运行超过 `seconds` 就中止并失败 |
| 装饰 | `Repeat` | 连续执行 `count` 次，`-1` 表示直到子节点失败 |
| 装饰 | `Chance` | 开始时按 `probability` 掷骰，没中则直接失败 |
| 动作 | `Wait` | 等 `seconds` 秒 |
| 动作 | `AlwaysSuccess` / `AlwaysFailure` | 每次返回成功 / 失败 |
| 动作 | `ClearTarget` | 清除目标 |
| 动作 | `FaceTarget` | 转向目标 |
| 动作 | `MoveToTarget` | 以 `speed` 横向走向目标，进入 `stopDistance` 即成功；只设横向速度，不跳 |
| 动作 | `AttackTarget` | 目标在 `range` 内时，每 `cooldown` 秒经受击流程扣 `damage` 点 HP；目标死亡才成功 |
| 动作 | `CastMagic` | 立即施放 `magic` 指定的 `.cmagic` 魔法，见「魔法」 |
| 条件 | `HasTarget` | 有目标时成功 |
| 条件 | `TargetInRange` | 目标在 `range` 内时成功 |
| 原版 | `NativeAction` | 让敌人执行一个原版动作（`action`，如 `PUNCH`），动画和判定都是原版的 |
| 原版 | `NativeMoveTo` | 用原版寻路和跳跃走向目标 |
| 原版 | `NativeFindTarget` | 用原版的搜索找目标 |

原版节点只在原版敌人上工作，挂在 NPC 上时三个都失败。树要驱动原版敌人的移动、跳跃和攻击，就必须用 `NativeMoveTo` 和 `NativeAction`；`MoveToTarget` 只设横向速度，`AttackTarget` 不播原版招式。`cl.helper_combat` 把原版节点放在 Fallback 前面，直接节点放在后面，所以非敌人躯体会落到直接节点上。

## 步进

- 树在宿主本帧的 `runPre` 执行完之后步进（宿主的子类 `runPre` 调了 `base` 时，等最外层返回），每次推进宿主自己的 TS（游戏帧）。不看真实时间：1 秒 = 60 帧。`Wait`、`Cooldown`、`Timeout` 等的秒数按这个换算。
- 下列情况不步进，计时也停，恢复后从中断处继续：
  - 游戏暂停（`Map2d.can_handle` 为假）；
  - 事件中：有脚本事件在执行，或躯体自己的移动脚本生效中；
  - 被动反应中：敌人不在常态（STAND）状态，即受击、眩晕等；躯体已死亡；
  - 宿主的 TS 为 0。
- 行为抛出异常时报告错误，中止行为并禁用它（`IsBehaviorEnabled` 为假）。行为仍挂着，`SetBehaviorEnabled(true)` 可以重新启用。

## 入口 API

`AIAPI` 在 `CradleLoader.AI` 命名空间。

### 生成 NPC：`AIAPI.Npcs`

- `Spawn(definitionId, map, position, instanceKey?)`、`SpawnAtAnchor(definitionId, map, anchorKey, instanceKey?)`、`Spawn(NpcSpawnRequest)`：返回 `AINpc`。失败时记录错误并返回 null。
- 只能生成在当前可写的地图上。`instanceKey` 在一张地图内唯一，省略时自动分配。
- `Find(instanceKey, map?)` 和 `GetAll(map?)` 查找已生成的 NPC。

`definitionId` 是 `.cnpc` 的 `Id`，或内置的 `custom.basic`（一个方块标记，能放魔法）。

```csharp
using CradleLoader.AI;
using CradleLoader.API;
using UnityEngine;

AINpc? guard = AIAPI.Npcs.Spawn(
    NpcSpawnRequest.At("custom.basic", CLAPI.Game.World.CurrentMap, new Vector2(10f, 20f))
        .WithKey("guard_1")
        .WithBehavior("mymod.chase")
        .WithBehaviorParameter("speed", 0.05));
AINpc? same = AIAPI.Npcs.Find("guard_1");
```

`.cnpc` 是 XML，根元素为 `<CNpc>`，没有子元素。在 CradleToolkit 里用 `NPC (.cnpc)` 项新建，保存时生成注册代码。双击 `.cnpc` 用表单编辑。属性：

| 属性 | 含义 |
| --- | --- |
| `Id` | 定义 id：ASCII，字母开头，之后可用字母、数字、`_`、`.`、`:`、`-` |
| `CharacterResource` | `类名.字段名`，指向一个 `PxlsCharacterHandle` 静态字段；该字段所在类型须标 `[CLResourceFolder]` |
| `InitialPose` | 初始姿势，默认 `stand` |
| `Width`、`Height` | 尺寸（格），默认 0.5 和 1 |
| `MaxHp`、`MaxMp` | 默认 100 和 100；`MaxHp` 须为正 |
| `HitType` | `None`（不被命中）、`Player` 或 `Enemy`，默认 `None` |
| `Faction` | 默认阵营 |
| `DefaultBehavior` | 生成后自动挂上的行为 id |

`.cnpc` 的 `Id` 不能是 `custom.basic`、`citycaster.default`、`citycaster.td`、`shadow.noel`。

### 挂到原版敌人和 NPC：`AIAPI.Actors`

- `Attach(M2Attackable)`：原版敌人，以及 `.cnpc` 和 `custom.basic` 的躯体。
- `Attach(M2EventItem)`：原版 NPC。挂接并启用行为后，原版 MovePat 换成行为树接管；事件脚本的 MovePat 命令在此期间被挡下，停止接管时按最后一次命令重放。
- `Find(...)`、`GetAll(map?)`、`Detach(...)`。`Detach` 还原原版 AI（敌人）或原版 MovePat（NPC）。

```csharp
AIActor? actor = AIAPI.Actors.Attach(enemy);   // enemy 是 NelEnemy
actor?.AttachBehavior("mymod.chase");
// ...
AIAPI.Actors.Detach(enemy);                    // 还原原版 AI
```

### AIActor

`AIAPI.Npcs` 返回的 `AINpc` 是 `AIActor` 的子类，另有 `InstanceKey`、`SetVisible`、`Despawn`。

- `AttachBehavior(behaviorId, parameters?)`：挂上并启用行为，替换已挂的行为。`parameters` 是参数的覆盖值，可以不传。行为 id 找不到或参数类型不符时返回 false。`DetachBehavior()` 卸下行为。
- `SetBehaviorEnabled(bool)`：关闭时中止当前运行的节点，行为保留。
- `SetTarget(M2Attackable)`：目标须在躯体所在的地图上，否则返回 false。`ClearTarget()` 清除。`Target` 在目标仍在地图上时返回它。
- `TryGetBehaviorParameter<T>(key, out T)`、`SetBehaviorParameter<T>(key, value)`。`RemoveBehaviorParameter(key)` 去掉覆盖：参数恢复为行为声明的默认值；没有声明默认值的从参数表删掉，节点改用节点目录的默认值。
- `HitTarget(target, damage, burstVx, burstVy)`：只打敌对阵营的目标，经原版受击流程，返回实际扣掉的 HP。
- `CastMagic(magicId)`：见「魔法」。
- `SetVelocity(Vector2)`：单位是格/帧。有物理的躯体（如原版敌人）只设横向走速，`y` 不生效，纵向由重力和跳跃决定。每次步进都要设，停下传 0。

`TryGetBehaviorParameter<T>` 在数值类型之间会换算：`number`、`integer` 参数用 `int`、`float`、`double` 等去读都行；`string`、`boolean` 参数要用对应的类型读。

```csharp
actor.SetBehaviorParameter("speed", 0.1);                  // 存为 double
actor.SetTarget(CLAPI.Game.World.CurrentPlayer);
actor.HitTarget(target, 10, 0.1f, -0.05f);
actor.CastMagic("mymod.fireball");
actor.SetVelocity(new Vector2(0.08f, 0f));                 // 有物理的躯体只认 x
```

### 替换和阵营

- `AIAPI.Replace`：让行为树接管原版敌人或原版 NPC，返回 `AIReplaceRule`，`Dispose()` 撤销。见 [Replace.md](Replace.md)。
- `AIAPI.Factions` 和 `AIAPI.Allies`：阵营表、敌对关系，以及己方魔物。见 [Factions.md](Factions.md)。

## 魔法

- 能放魔法的躯体实现了原版 `M2MagicCaster`：原版敌人，以及 `.cnpc` 和 `custom.basic` 的躯体。原版 NPC 不能放：`CastMagic` 节点失败，`AIActor.CastMagic` 返回 false。
- `CastMagic` 节点和 `AIActor.CastMagic` 都立即施放，不咏唱，不扣 MP。瞄准当前目标；没有目标时由躯体决定，`.cnpc` 朝面向的方向。
- 节点的 `waitFinish` 为真时，等魔法结束才成功。节点被中止时，已放出的魔法不收回。
- 魔法打哪一侧由阵营决定。躯体有阵营（覆盖、`.cnpc` 的 `Faction`，或 `custom.basic` 的 `neutral`）时按阵营换算，与 `HitTarget` 一致；中立阵营不命中任何躯体。没有阵营的，玩家侧躯体打敌人，原版敌人按它自己的 `mg_hit`。
- `magic` 填 `.cmagic` 的 `Id`。魔法本身见 [自定义魔法](../Magic/README.md)。

## 调试

控制台的 Debug 窗口里有一页 "AI"：

- 顶部：替换规则（种类、目标、行为、登记者、优先级、接管次数），以及阵营表和非默认的敌对关系。
- 当前地图的躯体列表，每行是 Key、Kind（Enemy、Custom NPC、Vanilla NPC）、Source（Manual，或 `Replace: 登记者`）、Behavior、State、HP 和 Target。State 是 Running、Disabled、`Paused: game` / `hit reaction` / `event`，或 No behavior。
- 选中一个躯体后显示阵营、位置、速度、朝向、目标和参数（只读）。行为树每个节点前面的标记是最近一次结果：R、S、F；亮色的节点是最近一次步进执行过的。敌人还有一行 Native AI，显示原版 AI 是否被行为树压制，以及它醒着与否、瞄准谁、正在执行的票据。
- 按钮：Enable / Disable、Detach、Reload、Clear target、Target player。

## 限制

- 不支持 `imports`。每个文件最多 256 棵树、10000 个节点。
- `.cai` 启动时读取；改了配置目录里的文件后用 `ai reload` 重读（见「来源和加载顺序」），模组 dll 里内置的要重启。
- 端口的 `{behavior.x}` 绑定只能用在数值端口（`number`、`integer`），`x` 要在 `behaviorAttributes` 里声明成 `number` 或 `integer`。写在别的端口上、名字没声明、参数类型不对，校验都报 CAI0221 错误（编辑器里显示，游戏里这个行为加载失败）。
- 原版节点只在原版敌人上工作。原版 NPC 没有血量：`Hp`、`Mp` 为 0，`IsAlive` 恒为真；也不能放魔法。
- `Npcs.Spawn` 和 `Allies.Spawn` 只能生成在当前可写的地图上。
- 阵营 id 为 1 到 64 个字符，只允许 `a-z`、`0-9`、`_` 和 `.`。
