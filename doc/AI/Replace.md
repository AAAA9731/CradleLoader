# 替换原版敌人与 NPC

`AIAPI.Replace` 让行为树接管原版敌人或原版 NPC。命中的对象不再由原版决策，决策和动作都由挂上的行为执行。
入口在 `CradleLoader.AI.AIAPI.Replace`，返回的 `AIReplaceRule` 用于撤销。

## 替换敌人

```csharp
using CradleLoader.AI;
using nel;

// 按 ENEMYID 替换
AIReplaceRule rule = AIAPI.Replace.Enemy(ENEMYID.SLIME_0, "mymod.bee_chase");

// 按谓词替换，只替换 HP 满的那些
AIAPI.Replace.Enemy(e => e.is_alive && e.get_hp() == e.get_maxhp(), "mymod.bee_chase",
    new AIReplaceOptions { Priority = 5 });
```

- 挂接时机：`NelEnemy.appear(Map2d, NOD.BasicData)` 之后。此时原版 `NAI` 已经创建。
- 挂上行为后，原版 `NAI.consider` 不再运行（由 `Patch_NAI_Consider` 压制）。原版票据队列仍由游戏执行，行为树通过
  `NAI.AddTicket` 等把动作交给原版，见下文"原版动作节点"。
- 行为树设置目标时同步写入 `NAI.AimPr`，原版票据据此朝向和追击。

## 替换 NPC

```csharp
// 按地图 key 与 NPC key 替换
AIAPI.Replace.Npc("map_key", "npc_key", "mymod.wander");

// 按谓词替换
AIAPI.Replace.Npc(item => item.key.StartsWith("guard_"), "mymod.guard");
```

- 挂接时机：`M2EventItem.appear(Map2d)` 之后。事件容器创建的所有原版 NPC 都经过这里，包括流浪 NPC。
- 接管时原版 `MovePat` 被替换为一个不移动的模式，移动由行为树控制（`AIActor.SetVelocity`：有物理的躯体设走速，没有物理的直接设速度）。
  接管期间事件脚本的 `MovePat` 命令不生效，最后一次被挡下的模式会记住，接管结束时装回。
- 原版 NPC 没有血量：`IsAlive` 恒为真，`Hp`、`Mp` 读数为 0。

## 登记选项

`AIReplaceOptions` 的字段：

| 字段 | 默认 | 说明 |
|---|---|---|
| `Parameters` | null | 传给行为的参数覆盖值（.cai 里 `behaviorAttributes` 声明的那些），与 `AttachBehavior` 的 `parameters` 相同。 |
| `Priority` | 0 | 同一对象命中多条规则时，优先级大的胜。 |
| `ApplyToExisting` | true | 登记时对当前地图上已有的对象立即生效。为 false 时只影响之后出现的对象。 |

同一对象命中多条规则时，优先级相同则后登记的胜。命中多条规则时（不论优先级是否相同）日志里记一次警告。
已经被 `AIAPI.Actors.Attach` 手动挂过行为的对象不套规则。手动挂接在替换之后发生时，替换的接管被清除。

## 撤销

```csharp
rule.Dispose();
```

撤销时，这条规则接管的对象解除行为：敌人恢复原版 `consider`，NPC 恢复原版 `MovePat`。
之后其它仍有效的规则会对这些对象重新挑选一次。`AIAPI.Replace.Rules` 列出当前有效的规则。

每条规则记录 `Owner`（登记者的模组名）、`Matched`（累计接管次数）、`IsDisposed`。调试页的 "Replace rules" 块显示同样的信息。

## 暂停规则

行为树在以下状态不步进，原版对象照常处理：

- 被动反应：敌人不在普通站立状态（受击、眩晕、吸收、OD 激活、召唤中等，原版 `isNormalState()` 为假），或已经死亡。由原版处理，期间行为树暂停。原版 NPC 没有这一条。
- 事件状态：有脚本事件执行中，或躯体自己的移动脚本生效中。
- 地图不可处理（`Map2d.can_handle` 为假）。

暂停期间行为树的计时不推进，恢复后从中断处接着跑。

## 原版动作节点

原版动作节点（分类 "Vanilla"，编辑器里的说明以 "Vanilla:" 开头）让行为树复用这只敌人自己的动作。
动画、判定、伤害都是原版的，节点只决定何时开始、何时算完成。宿主不是原版敌人时（NPC）这些节点失败。

| 节点 | 作用 |
|---|---|
| `NativeAction` | 把一个 `NAI.TYPE` 动作加入原版票据队列。端口 `action`、`priority`（默认 10）、`waitRecovery`（默认 true）。 |
| `NativeMoveTo` | 用原版 `AddMoveTicketFor` 寻路、跳跃走向目标，进入 `stopDistance` 即成功。 |
| `NativeFindTarget` | 调原版 `NAI.FD_SearchPlayer` 找玩家，找到就设为目标。 |

`NativeAction` 的完成判断：

- 票据 quit 后，若 `waitRecovery` 为真，等它从原版队列移除（原版 `after_delay` 倒数完，即硬直结束）再成功。
- 票据 `isError()` 时失败。
- 第一次检查时票据已 quit 且 `t` 仍为 0（原版没有执行它），且动作不是 `WAIT`，视为这只敌人不支持，失败。
- `BACKSTEP` 用 `AddTicketBackStep(priority, 6, 15)`，原版拒绝加入（返回 null）时失败。

中断时，仍在等待的票据被 quit，由原版流程移除。

### 各敌人支持的动作（0.30）

以下是 0.30 各敌人类 `readTicket` 实现的动作。0.29 未逐一核对。表中没有的动作，`NativeAction` 失败。

| 类 | 支持的 NAI.TYPE |
|---|---|
| NelNBossSpider | APPEAL_0 BACKSTEP GAZE GUARD_1 GUARD_2 MAG MAG_0 MAG_1 MAG_2 PUNCH PUNCH_0 PUNCH_1 PUNCH_2 WAIT WALK WALK_TO_WEED |
| NelNBoss_Nusi | GAZE MAG MAG_0 PUNCH PUNCH_0 WAIT WARP |
| NelNEHome | BACKSTEP GAZE GUARD_0 GUARD_1 MAG_1 WAIT WALK |
| NelNEmpress | BACKSTEP GUARD GUARD_0 MAG MAG_0 PUNCH PUNCH_1 WAIT WALK |
| NelNFox | BACKSTEP GAZE GUARD MAG MAG_0 MAG_2 PUNCH_2 PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNFrog | BACKSTEP GAZE PUNCH PUNCH_0 WAIT WALK WALK_TO_WEED |
| NelNGecko | BACKSTEP MAG PUNCH PUNCH_0 WAIT WALK |
| NelNGolem | GAZE GUARD_0 MAG PUNCH WAIT WALK |
| NelNGolemToy | WAIT WALK |
| NelNGolemToyMkb | GAZE GUARD PUNCH PUNCH_0 WAIT WALK |
| NelNGolemToyRainMaker | GAZE PUNCH WAIT |
| NelNHoneycomb | GUARD GUARD_0 MAG MAG_2 PUNCH WAIT WALK |
| NelNLaboMechBase | AWAKE SLEEP WALK |
| NelNLaboMechFly | GUARD_1 GUARD_2 WAIT WALK |
| NelNLeech | APPEAL_0 BACKSTEP GUARD GUARD_0 PUNCH PUNCH_2 PUNCH_WEED WAIT WALK |
| NelNLeechQueen | BACKSTEP GAZE GUARD PUNCH PUNCH_0 PUNCH_1 WAIT WALK |
| NelNMage | BACKSTEP GAZE MAG MAG_0 PUNCH_WEED WAIT WALK WALK_TO_WEED WARP |
| NelNMechGolem | GUARD GUARD_0 MAG MAG_1 WAIT WALK |
| NelNMimic | AWAKE BACKSTEP GUARD_2 MAG PUNCH PUNCH_0 PUNCH_2 WAIT WALK |
| NelNMush | GAZE GUARD MAG MAG_0 MAG_1 MAG_2 PUNCH PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNNusiTentacle | BACKSTEP GUARD MAG PUNCH PUNCH_0 PUNCH_1 PUNCH_2 WAIT WARP |
| NelNPentapod | GAZE MAG MAG_0 PUNCH PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNPentapodHead | GUARD MAG MAG_0 WAIT WALK |
| NelNPig | BACKSTEP GUARD MAG PUNCH PUNCH_0 PUNCH_1 PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNPuppy | BACKSTEP GAZE MAG_0 PUNCH PUNCH_0 PUNCH_2 PUNCH_WEED WALK WALK_TO_WEED |
| NelNRamda | GAZE PUNCH PUNCH_WEED WAIT WALK WALK_TO_WEED |
| NelNRoaper | BACKSTEP GUARD GUARD_0 PUNCH PUNCH_0 PUNCH_1 PUNCH_WEED WAIT WALK |
| NelNSGWall | GAZE SLEEP WAIT WALK |
| NelNSlime | APPEAL_0 AWAKE BACKSTEP GAZE PUNCH PUNCH_0 PUNCH_1 PUNCH_2 PUNCH_WEED WALK WARP |
| NelNSnake | GAZE GUARD_0 GUARD_1 PUNCH PUNCH_0 PUNCH_1 PUNCH_WEED WAIT WALK |
| NelNSponge | GAZE MAG PUNCH WAIT WALK |
| NelNUni | GUARD MAG MAG_0 PUNCH_WEED WAIT WALK WALK_TO_WEED |
