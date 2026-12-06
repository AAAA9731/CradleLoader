# 阵营、己方魔物与换色

`CradleLoader.AI.AIAPI.Factions` 管理阵营表和敌对关系。`AIAPI.Allies` 基于它生成己方魔物：一只原版敌人，帮玩家打敌人，不伤玩家。

## 阵营表

内置阵营 `Factions.Player`（`"player"`）、`Factions.Enemy`（`"enemy"`）、`Factions.Neutral`（`"neutral"`）。
默认关系：player 与 enemy 敌对，其余两两中立，同一阵营友好。

```csharp
using CradleLoader.AI;

AIAPI.Factions.Define("mymod.ally");                       // 登记，重复登记无害
AIAPI.Factions.SetRelation(AIAPI.Factions.Player, "mymod.ally", AIFactionRelation.Friendly);
AIAPI.Factions.SetRelation(AIAPI.Factions.Enemy, "mymod.ally", AIFactionRelation.Hostile);

AIFactionRelation r = AIAPI.Factions.RelationOf("mymod.ally", AIAPI.Factions.Enemy); // Hostile
```

- 阵营 id 为 1 到 64 个字符，只允许小写字母、数字、下划线和点。
- `SetRelation` 对称，两个 id 都必须已登记；同一 id 与自己的关系固定为 `Friendly`，`SetRelation` 传两个相同的 id 会抛 `ArgumentException`。
- `RelationOf` 对未登记的 id 也能查，按默认规则算。

### 躯体的阵营

`AIAPI.Factions.Of(mover)` 按以下顺序取值：

1. 覆盖值：`AIAPI.Factions.Set`、`AIActor.SetFaction`、`NpcSpawnRequest.WithFaction` 设置的，或 `Allies.Spawn` 给的；
2. NPC 提供者给的默认阵营（`.cnpc` 里写的，或 `custom.basic` 的 `neutral`）；
3. 玩家侧躯体（`M2AttackableP`）为 `player`；
4. 原版敌人（`NelEnemy`）为 `enemy`；
5. 其余为 `neutral`。

`WithFaction` 只检查阵营 id 的格式；未登记（`Define`）的阵营在 `Npcs.Spawn` 时报错，不生成躯体。

```csharp
AIAPI.Factions.Set(enemy, "mymod.ally");   // 覆盖
AIAPI.Factions.Set(enemy, null);           // 清除覆盖，恢复按类型判定
```

覆盖在躯体所在地图关闭时自动清除。玩家（`M2MoverPr`）跨图存在，覆盖不随换图清除，躯体销毁时清除。

## 敌对关系的作用范围

阵营影响以下四处：

| 位置 | 规则 |
|---|---|
| 行为树目标选择 | 原版敌人的 `NativeFindTarget` 节点只选与它敌对的目标。有阵营覆盖的敌人，原版搜索委托换成"找敌对的、活着的躯体"，感知和原版一样：醒着、在感知距离内看得见才算，取最近的。清除覆盖时还原原来的搜索委托。 |
| 行为树攻击 | `AttackTarget` 节点与 `AIActor.HitTarget` 只打敌对的目标，否则失败或返回 0。 |
| 原版射线 | 攻击方或目标至少一方有阵营覆盖，且两者关系不是敌对时，射线不命中。只能去掉命中。 |
| 原版敌人选目标 | 没有覆盖的原版敌人也把与它敌对的、有覆盖的躯体（比如己方魔物）当候选，和玩家按同样的感知规则比。 |
| 被打类型与攻击方 | 有覆盖的躯体，按阵营换算原版的 PR、EN 两位，其它位不动（见下）。 |

**限制**：原版的命中判定只有 PR、EN 两侧，阵营只能去掉命中、不能加命中。两个在同一侧的自定义阵营（例如都与玩家同侧的 `ally_a` 和 `ally_b`）
就算设成敌对，原版射线也打不到对方，因为原版先按两位判定就已经不命中了；行为树的 `AttackTarget`、`AIActor.HitTarget` 按阵营表判断，不受这个限制。
原版攻击里不经过 `mg_hit` 的射线构造（直接调 `makeRay` 等）未逐一核对，阵营对它们是否生效需要游戏内确认。

### 两位换算

原版的被打类型（`getHitType`）和攻击方的阵营位（`NelEnemy.mg_hit`）都是 `PR`（1）、`EN`（2）两位：

- `PR` 当且仅当与原版敌人侧敌对；`EN` 当且仅当与玩家侧敌对。
- 被打类型：PR 位的躯体被敌人侧的射线打，EN 位的被玩家侧的射线打。原版射线的 PR 分支只认玩家类躯体（`M2AttackableP`），所以别的躯体（比如被覆盖了阵营的原版敌人）只要有一侧会打它，被打类型就一律换成 EN，具体哪一侧能打中由阵营否决（`can_hit`）决定。
- 攻击方：`mg_hit` 的 PR 位让射线打 EN 型目标（敌人），EN 位让它打 PR 型目标（玩家侧）。
- 两位都为 0 的被打类型（如 `NONE`，表示不可被打）保持不变，有阵营也不会变得可以被打。
- 魔法（`CastMagic`）的阵营位同攻击方：有阵营（覆盖，或 `.cnpc` 的默认阵营）的躯体按阵营换算。中立阵营换算为 0，魔法不命中任何躯体。

所以己方魔物（`player` 阵营，与 enemy 敌对）的 `mg_hit` 只含 PR 位，它的射线打敌人，不打玩家。原版敌人的射线只有 PR 位，本来打不到非玩家类躯体；场上有与敌人侧敌对的这类躯体（己方魔物、敌对阵营的魔物）时，加载器在射线判定期间临时给它补上 EN 位，没有阵营覆盖的目标照原版判定（原版敌人之间仍然互相打不到），所以己方魔物会被敌人的攻击打中。

## 己方魔物

```csharp
using CradleLoader.AI;
using UnityEngine;

// 在当前地图 (x=10, y=20) 生成一只史莱姆，阵营 player，挂上跟随玩家并打敌人的行为
AIActor? slime = AIAPI.Allies.Spawn("SLIME_0", new Vector2(10f, 20f), "mymod.ally_slime");
```

- **先载资源**：原版只在进图时为图上的敌人准备贴图和音效，图打开后现生成的敌人要等资源载完。
  先调用 `AIAPI.Allies.Prepare("SLIME_0")`，等它返回 `true` 再 `Spawn`（比如每帧调一次，或进图时就调）。
  `Spawn` 在资源还在载入时返回 null 并报 "still loading"；某个 PXL 载入出错（或取不到）时返回 null 并报 "failed to load"。两种情况都不会留下半成品。`Prepare` 只返回 bool，不区分原因。
  换图后资源可能被清掉，要重新 `Prepare`。
- `enemyId` 是原版 `ENEMYID` 名（如 `SLIME_0`）。未定义时返回 null 并记录错误。
- `faction` 默认 `Factions.Player`，`map` 省略时为当前地图，只能是当前可写的地图。
- 出场流程与原版 `SummonerPlayer` 的突然出场一致（`NDAT.createByKey` → `assignMover` → `setTo` → `quitSummonAndAppear`），
  但不经召唤器：没有召唤器的计数，不计入战斗房间的清场，击杀时也不调用召唤器的回调。
- 击杀奖励：己方魔物打死敌人时，原版按攻击方的 `initPublishKill` 给攻击方经验，因此经验给的是魔物本身，玩家不加经验。
- 死亡时原版照常掉落道具和魔力（`killEnemyManaSplash`）。
- 默认挂上的色调见下文。`behaviorId` 挂不上时销毁敌人并返回 null。
- 替换规则（`AIAPI.Replace.Enemy`）在 `assignMover` 时就会套用，早于挂接。若该敌人恰好匹配某条规则，
  不传 `behaviorId` 的己方魔物会跑规则的行为。

### 谁来驱动它

- **不传 `behaviorId`（推荐）**：由原版 AI 驱动。它的搜索换成了"找敌对的目标"，看见敌人就会走过去用原版的招式打，和原版敌人一样有睡醒、感知距离。
- **传 `behaviorId`**：行为树完全接管，原版 AI 停下，移动、攻击都由树来做。树里要自己找目标：`NativeFindTarget` 用敌人的原版搜索，找到的已经是敌对的目标；
  `AttackTarget` 只打敌对的目标。内置的 `cl.helper_combat` 会先看有没有目标，没有就用 `NativeFindTarget` 找，再靠近、攻击。

反过来，原版敌人（没有阵营覆盖的）也会盯上与它敌对的己方魔物：原版的默认搜索只看玩家，CradleLoader 在场上有阵营覆盖的躯体时把它们也算进候选，
感知规则和找玩家时一样，谁离得近、看得清就先打谁。

## 换色

原版敌人身上有一圈闪动的光晕，默认是红的。己方魔物生成时光晕换成蓝的（`AIAPI.Allies.DefaultAura`），这是分辨敌我最明显的标记；
身体的乘法色调（`SetTint`）对红色的敌人几乎看不出变化。

```csharp
AIAPI.Allies.SetAura(enemy, new Color(0.25f, 0.6f, 1f));  // 光晕换成蓝的
AIAPI.Allies.SetAura(enemy, null);                         // 恢复原版的红光晕
AIAPI.Allies.DefaultAura = new Color(0.3f, 1f, 0.5f);      // Spawn 套用的默认光晕颜色
```

```csharp
AIAPI.Allies.SetTint(enemy, new Color(1f, 0.5f, 0.5f));   // 乘在原版顶点色上
AIAPI.Allies.SetTint(enemy, Color.white);                 // 清除
AIAPI.Allies.DefaultTint = new Color(0.6f, 0.85f, 1f, 1f); // Spawn 套用的默认色，初值为浅蓝
```

- 原版敌人每次重建网格时，`EnemyMeshDrawer.BasicColorInit` 之后乘上色调（身体图层的顶点色），`EnemyAnimatorPxl.clearBaseMd` 之后同样处理法线层。
- 受击闪烁、冻结等特效的颜色（`CMul`、`CAdd`）仍在其上叠加。
- 不同于 `EnemyAttr` 的元素变体（它改 `base_color` 等），色调与它互不影响。
- 只有 `EnemyAnimatorBase` 及其子类画的身体图层换色；由其它 `EnemyMeshDrawer` 子类画的部分（如眼睛、边框、附属的颈部）不换色。
- `Factions.Set` 不改色调；`Allies.Spawn` 生成时套用 `DefaultTint`。

## 调试

AI 调试页选中躯体时显示 `Faction`；页头列出已登记的阵营和非默认的关系。
