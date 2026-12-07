# 自定义粒子特效（.ceffect）

`.ceffect` 是一个文本文件，正文是游戏原版的粒子脚本（`.particle` 的写法），文件里再用分节头标出每个粒子和时间线。模组的 `.ceffect` 随 dll 嵌入，游戏启动时登记进原版的粒子加载器，之后按 key 播放。

在 CradleToolkit 里：添加 → 新建项 → CradleLoader → Particle Effect (.ceffect)。编辑器的上方列出文件里的分节（Effects in this file），下方是源码和问题列表。保存后生成 `X.ceffect.g.cs`，见下文。

## 文件格式

分节头独占一行，有三种：

| 分节头 | 种类 | 怎么播放 |
| --- | --- | --- |
| `/* ___ KEY ___ */` | Particle，单粒子 | `SpawnParticle` |
| `/* ___ SETTER.KEY ___ */` | Timeline，SETTER 时间线 | `PlayTimeline` |
| `/* ___ AGD.KEY ___ */` | AttackGhost，攻击残影（AGD） | 只能用 `ContainsAttackGhost` 查询 |

规则：

- KEY 只含字母、数字和下划线。
- 同一种分节的 KEY 在所有 `.ceffect` 之间不能重复。粒子、时间线、残影分别查重。
- 分节头之后、下一个分节头之前的行是正文，原样交给原版加载器。正文的写法见原版 `.particle` 脚本，CradleLoader 只读分节头和 `@` 行。
- `@名字` 单独一行，名字是另一个 `.ceffect` 的文件名（不带扩展名）。先找同一个模组里的文件，没有再找别的模组里同名的（有多个时取程序集名排在前面的）；找到了就把内容合并到前面，找不到的 `@` 行原样交给原版。循环引用是错误。
- 文件名（去掉 `.ceffect`）只能用字母、数字和下划线，同一个模组里不能重名；不同模组可以有同名文件，互不影响。嵌入资源名的最后一段就是文件名，所以 `MyMod.Sparks.ceffect` 的文件名是 `Sparks`。和原版粒子文件同名（如 `magic`）不影响原版：模组的文件都合并进加载器自己的运行时文件，不会顶替原版文件。
- 分节 key 是全局的（游戏按 key 找粒子和时间线），要带模组前缀；在 VS 里新建 `.ceffect` 时模板里的 key 会自动加上模组 Id 前缀。
- 出错的文件只跳过它自己，记一条错误，其余照常登记：同一个模组里重名的（先排到的留下）、分节 key 和别的文件撞车的、分节头写错解析不了的。
- 单个文件最多 2097152 个字符，所有文件合计最多 16777216 个字符。

最小的例子（模板里的内容，文件名 `Sparks.ceffect`）：

```
/* ___ Sparks_spark ___ */
count 12
maxt 36
type CIRCLE
zm 12 24
slen 0 48
alp 255 0

/* ___ SETTER.Sparks_preview ___ */
Sparks_spark
```

`Sparks_spark` 是单粒子，正文是原版的粒子参数。`SETTER.Sparks_preview` 是时间线，正文是原版的 SETTER 脚本，这里直接引用了同一文件里的粒子。

## 生成的 key

保存后生成 `X.ceffect.g.cs`（`X` 是文件名），是一个 `internal static class X`，和文件里的分节对应：

| 生成的成员 | 类型 | 对应的分节 |
| --- | --- | --- |
| `X.Particles.<KEY>` | `ParticleKey` | `/* ___ KEY ___ */` |
| `X.Timelines.<KEY>` | `TimelineKey` | `/* ___ SETTER.KEY ___ */`（不含 `SETTER.`） |
| `X.AttackGhosts.<KEY>` | `AttackGhostKey` | `/* ___ AGD.KEY ___ */`（不含 `AGD.`） |

生成的类只在本程序集里可见，命名空间跟项目的默认命名空间一致。

## 注册

- **自动**：游戏启动时，各模组程序集里名字以 `.ceffect` 结尾的嵌入资源都会被登记。CradleToolkit 会把项目里的 `.ceffect` 设成 EmbeddedResource。
- **手动**：`ParticlesAPI.Effects.Files.RegisterEmbedded(Assembly owner, string resourceName, string virtualName = null)`，可以指定文件名。在模组的 Awake 里调用；登记已经封存之后再调用会抛 `InvalidOperationException`。
- `ParticlesAPI.Effects.Files.Registered` 列出已登记的文件（`EffectFileRecord`，有 `Owner`、`ResourceName`、`VirtualName`），`IsSealed` 表示是否已封存。

## 播放

`CradleLoader.Particles.ParticlesAPI.Effects` 是入口：

| 成员 | 作用 |
| --- | --- |
| `ContainsParticle(key)`、`ContainsTimeline(key)`、`ContainsAttackGhost(key)` | key 是否已登记。参数可以是生成的 `ParticleKey` 等，也可以是字符串 |
| `SpawnParticle(key, request)`、`TrySpawnParticle(key, request, out runtime, out failure)` | 生成单粒子。`Spawn` 失败时抛 `InvalidOperationException`；`Try` 失败时返回 `false`，原因在 `EffectPlayFailure` |
| `PlayTimeline(key, request)`、`TryPlayTimeline(key, request, out runtime, out failure)` | 播放 SETTER 时间线，失败的处理同上 |
| `BeginScope()` | 开一个 `EffectScope`，`Dispose()` 时停止它播放过的全部实例 |

`EffectPlayFailure` 的值：`MapNotLoaded`（没有地图，或目标层还没就绪）、`KeyNotFound`、`EffectContainerFull`（特效容器满了）、`TargetUnavailable`（跟随的目标此刻不可用）。

坐标都是地图坐标（格）。

`ParticleSpawnRequest`（`ParticleSpawnRequest.At(x, y, z = 0)` 创建）：

| 成员 | 作用 |
| --- | --- |
| `WithLife(frames)` | 寿命帧数，至少为 1（否则抛 `ArgumentOutOfRangeException`）。只有模板声明了 `time maxt`（原版的 rep_time）时才生效；不调用时按模板的 `maxt` 播放 |
| `WithDelay(frames)` | 延迟 `frames` 帧起播，不能为负。与 `WithStartAge` 共用起播偏移，后调用的覆盖前一个 |
| `WithStartAge(frames)` | 起播时已经过去 `frames` 帧，不能为负。与 `WithDelay` 共用起播偏移，后调用的覆盖前一个 |
| `OnLayer(layer)` | 所在层 |

`EffectPlayRequest`（`EffectPlayRequest.At(x, y)` 或 `Following(...)` 创建）：

| 成员 | 作用 |
| --- | --- |
| `At(x, y)` | 固定的地图坐标 |
| `Following(target, onTargetLost = StopTimeline)` | 跟随一个 `IMapDrawTarget`，如 `MagicObject`、`MagicEntity`。目标没了按 `onTargetLost` 处理 |
| `Follow(owner, point)` | 跟随原版的角色或怪物（`IEfPInteractale`），`point` 是 `EffectFollowPoint`：`Caster`、`Target`、`Hip`、`Head`、`MagicPosition`（魔法当前位置；旧名 `Source` 已过时，效果相同）、`Destination`、`MagicCircle`，各值取的是哪个点见 API 注释。与 `Following` 不能同用 |
| `OnLayer(layer)` | `EffectLayer.World`（普通层，默认）或 `WorldTop`（顶层） |
| `Set(key, value)` | 本次播放的变量，值是数字或字符串，脚本里用 `&key` 引用 |

`EffectRuntime` 是播放的句柄：`Key`、`IsAlive`、`State`（`EffectRuntimeState`：`Playing`、`Stopped`、`Completed`），`Stop(mode)` 和 `Dispose()`。`Stop` 的 `mode` 是 `EffectStopMode`：

- `TimelineOnly`：只停时间线本身，它派生的粒子继续播完。
- `IncludeSpawnedEffects`（默认）：派生的粒子一起停。

`EffectTargetLostBehavior` 是跟随的目标没了之后的处理：

- `StopTimeline`（默认）：停掉时间线，已经生成的粒子播完。
- `Freeze`：时间线继续按脚本跑，粒子停在最后跟到的位置。
- `StopAll`：粒子也立即清掉。

```csharp
using CradleLoader.Particles;
using CradleLoader.Particles.Effects;

if (!ParticlesAPI.Effects.TrySpawnParticle(Sparks.Particles.Sparks_spark,
        ParticleSpawnRequest.At(x, y).WithLife(20), out EffectRuntime spark, out EffectPlayFailure failure))
{
    // failure 说明没有生成的原因
}
```

在魔法里，`context.Magic.PlayEffect(key, position)` 播放一次粒子或时间线，要传变量或跟随目标时用 `PlayEffect(key, request)`；原版手雷的爆炸有现成的 `context.Magic.PlayBombExplosion(position, radius)`。见 [自定义魔法](../Magic/README.md)。

一段跟着魔法对象走、结束时统一停止的时间线：

```csharp
using (EffectScope scope = ParticlesAPI.Effects.BeginScope())
{
    scope.PlayTimeline(Sparks.Timelines.Sparks_preview,
        EffectPlayRequest.Following(missile, EffectTargetLostBehavior.StopTimeline).Set("power", 2));

    await context.DelayFramesAsync(60, cancellationToken);
}   // 离开 using：停止 scope 里的全部实例
```

## 调试

游戏里打开模组控制台（见 [模组控制台](../DevConsole/README.md)），调试窗口跟着打开，切到 **Particles** 页。这一页列出已加载模组登记的 `.ceffect`；改了文件要重新构建模组、重启游戏才看得到。

- 顶部显示登记了几个文件。一个都没有时提示去模组里加；登记出错时提示看 BepInEx 日志。
- **Files**：左边列出文件，每个文件下面写着分节数和它来自哪个程序集。
- **Preview**：上面的 **Definitions** 列出选中文件的分节（种类、名字、行号），点一个选中；下面在隔离的离屏画面里播放它，不改动地图。`X`、`Y`、`Z` 是播放位置，`Life(fr)` 是帧数（至少 1），`Zoom` 调画面缩放。按钮有 **Play / restart**、**Stop**；**Loop** 开着时每次播完隔 0.6 秒重播。
- **Source**：显示选中文件的源码。
