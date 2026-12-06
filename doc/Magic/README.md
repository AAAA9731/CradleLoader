# 自定义魔法（Magic）

模组可以加新的魔法：有名字、图标、MP 消耗和咏唱时间，施法时运行一段 C# 代码。用 CradleToolkit 写 `.cmagic` 定义文件，保存时生成注册代码；施法逻辑写在旁边的 `X.cmagic.cs` 里。CradleLoader 启动时扫描模组程序集里的定义，把它们装进原版的魔法表。

## 三个文件

一个魔法由三个文件组成，文件名（不含扩展名）就是生成的类名，所以要是合法的 C# 标识符，且不是关键字。

| 文件 | 谁写 | 内容 |
| --- | --- | --- |
| `X.cmagic` | 编辑器 | 静态参数（XML）：Id、名字、说明、图标、基本数值、自定义属性 |
| `X.cmagic.cs` | 作者 | `RunAsync`，施法时运行的代码，是 `X` 这个类的另一半 |
| `X.cmagic.g.cs` | 生成器 | 保存 `.cmagic` 时生成：注册入口、`Id` 常量、基本数值和自定义属性的静态成员。不要改，下次保存会覆盖 |

`X.cmagic.cs` 只在缺少时补建，已有的文件不会被整体覆盖。

## 定义文件

在 CradleToolkit 里：添加 → 新建项 → CradleLoader → Magic (.cmagic)。新建的文件带有 `X.cmagic` 和 `X.cmagic.cs` 两个文件，新建时 Id 按「项目名.文件名」（小写）生成。双击 `.cmagic` 打开表单编辑器。

根元素的属性：

| 属性 | 含义 |
| --- | --- |
| `Version` | 格式版本，现在是 `1` |
| `Id` | 字符串 Id，至少两段，段之间用 `.` 连，每段是合法的 C# 标识符，如 `mymod.fireball`。存档里存的是 CradleLoader 分配的数字，不是这个字符串。发布后不要改 |
| `Name` | 魔法菜单里的名字。写文字，或写 `&&key`（取 `.clang` 里的文案，跟随游戏语言）。空白时显示 Id |
| `Description` | 菜单里名字下面的说明，写法同 `Name` |
| `Icon` | Res 图片的 id，如 `Icons.Fireball`，即 `.cres` 生成的 `类名.字段名`（和 CUI 的 Image 下拉里一样）。空着用原版火球（Energy Ball）的图标 |

`<Base>` 的属性是原版魔法的数值。编辑器里分成 Casting、Mana、Combat 三组：

| 属性 | 编辑器里的名字 | 游戏里的意思 |
| --- | --- | --- |
| `MpCost` | MP cost | 施法花掉的 MP，≥ 0 |
| `CastTime` | Chant time (frames) | 咏唱帧数，取整。60 帧约 1 秒 |
| `PrepareTime` | Wind-up (frames) | 开始施法到咏唱条开始涨的帧数，默认 14 |
| `MpCrystalizeRatio` | Mana dropped | 敌人盯着玩家时，花掉的 MP 中散成魔力的比例（0–1）。不在战斗时全部散出，谜题房间一点都不散 |
| `NeutralCrystalizeRatio` | Recollectable share | 散出的魔力中玩家也能吸回的比例（0–1），其余只有敌人能吸 |
| `ManaDrainLock` | Absorb lock (frames) | 施法后玩家不能吸魔力的帧数，默认 5。没有敌人盯上玩家时最多 60 |
| `ProjectilePower` | Projectile power | 投射物相撞时的力量：大的打破小的，相等则两个都破。默认 100 |
| `ShotgunRatio` | Shotgun ratio | Shotgun 技能提前发射这个魔法时，伤害是它基础伤害的这个倍数。默认 1.5 |
| `SuperArmorTiredTime` | Super armor stagger (frames) | 命中霸体中的敌人时让它僵直的帧数，至少是敌人自己的值，大型敌人减半。Shotgun 也用它。默认 0 |

`MpCost`、`CastTime`、`MpCrystalizeRatio`、`NeutralCrystalizeRatio` 没写时为 0。数值为负、比例超出 0–1 时，启动时记错误并跳过这个魔法。

`<Properties>` 里的每一行生成一个 `public static` 只读属性，代码里直接用名字读：

| 属性 | 含义 |
| --- | --- |
| `Name` | C# 标识符，不是关键字，同一个魔法里不能重复，也不能和生成的成员（`Id`、`MpCost` 等）同名 |
| `Type` | `Int`、`Float`、`Bool` 或 `String`，生成 `int`、`float`、`bool`、`string` |
| `Value` | 和 `Type` 对得上：整数、数字（如 `2.5`）、`true` 或 `false`，或任意文字 |

## 编辑器

定义编辑器顶部是魔法的预览（图标、名字、说明），下面按组排字段：Basics（Id、Name、Description、Icon）、Casting、Mana、Combat、Custom properties、Code。Custom properties 是一张表，可以加行、删行、上下移动，名字重复或值和类型对不上时表格下面报错。

Code 组的 **Go to RunAsync** 补上缺的代码：没有 `X.cmagic.cs` 就建一个，没有 `RunAsync` 就补一个空的（已有同名方法时不动），然后跳到它。文件名不能当 C# 类名时会先提示改名。

## RunAsync

每个魔法的 `X.cmagic.cs` 里有这一个方法，签名固定：

```csharp
private Task RunAsync(MagicRuntimeContext context, CancellationToken cancellationToken)
```

- 每次正式施法调用一次。每次施法都有自己的 code-behind 实例，实例字段在并发施法之间互不影响。
- Task 存活期间魔法就在运行。Task 完成、被取消或抛出异常，魔法立即结束；这次施法创建的 `MagicObject`、挂载的图片和动画随之释放。
- 原版魔法实体被击杀，或它所在的容器销毁（如换图）时，`cancellationToken` 被取消：正在等的 `await` 抛出取消异常，`finally` 照常执行。
- Task 抛出的异常记进错误日志，控制台的 `errors` 命令可以看到。
- 时间单位是帧。`context.Clock.DeltaFrames` 是本 Tick 的帧增量，正常速度下为 1；时停、慢放时变小，等待也随之拉长。
- `await` 之后的续体在游戏主线程上执行。
- 需要持续运行的魔法循环 `await context.NextTickAsync(cancellationToken)`；Task 一结束魔法就结束。

## 运行时 API

以下类型都在 `CradleLoader.Magic.Runtime` 里。坐标都是地图坐标（格，tile），不是像素。

### MagicRuntimeContext

| 成员 | 作用 |
| --- | --- |
| `Definition` | 本次施法的 `MagicDefinition`，含 Id、名字、基本数值 |
| `InstanceId` | 本进程内这次施法的序号，日志对号用 |
| `Clock` | `MagicClock`：`DeltaFrames`（本 Tick 的帧增量）、`ElapsedFrames`（累计帧数）、`Ticks`（推进次数） |
| `Self` | `MagicEntity`，施法出来的魔法实体 |
| `Caster` | 施法者（`m2d.M2Attackable`），已离场时为 `null` |
| `Player` | 当前玩家（`nel.PR`），不在场时为 `null` |
| `Map` | 当前地图（`m2d.Map2d`），没有地图时为 `null` |
| `World` | `MagicWorldServices` |
| `Magic` | `MagicApi`，创建对象和播放粒子 |
| `NextTickAsync(ct)` | 等到下一个 Tick |
| `DelayFramesAsync(frames, ct)` | 等若干帧，单位同 `DeltaFrames`；帧数不为正时等同 `NextTickAsync` |
| `WaitUntilAsync(predicate, ct)` | 等到谓词为真。谓词每 Tick 在主线程求值一次，别在里面做重活 |

### MagicEntity

| 成员 | 作用 |
| --- | --- |
| `Position` | 地图坐标 |
| `Velocity` | 每帧位移（格/帧）。`Integrate(clock)` 按它推进一步，即 `Position += Velocity * DeltaFrames` |
| `IsAlive` | 原版实体还是这次施法的那一个。为 false 后，`Position` 和 `Velocity` 读到最后已知值，写入也只更新这些值，不写回原版实体 |
| `IsFacingRight` | 施法朝向 |
| `AimPosition` | 原版为这次施法算出的瞄准点 |
| `Explode(at, radius, hpDamage, mpDamage = 0)` | 在 `at` 处以 `radius`（格）为半径做爆炸判定，只命中施法者敌对的一侧（玩家放的打敌人，敌人放的打玩家侧，中立阵营放的谁也不打），每个目标最多命中一次；命中了任何东西返回 `true` |
| `PlaySound(cue)` | 在实体位置播放原版音效 |

### MagicWorldServices

| 成员 | 作用 |
| --- | --- |
| `FrameCount` | 原版的全局帧计数 |
| `IsNight`、`DangerLevel` | 当前是否夜晚，当前危险度 |
| `NextFloat()`、`NextFloat(min, max)`、`NextInt(minInclusive, maxExclusive)` | 随机数。每次施法有自己的随机源，不影响原版的随机 |
| `IsInCamera(center, width, height, marginPixels = 0)` | 以 `center` 为中心、`width` × `height`（格）的矩形是否在镜头内，`marginPixels` 为向外扩的像素数，用于"飞出画面就结束"。没有地图时为 `false` |
| `Enemies` | 当前地图上活着的敌人，每次访问返回一个新列表 |
| `FindNearestEnemy(from, maxDistance)` | 离 `from` 最近的活着的敌人，距离不超过 `maxDistance`；没有时返回 `null` |

### MagicApi

| 成员 | 作用 |
| --- | --- |
| `CreateObject()` | 创建一个 `MagicObject`，归这次施法所有。魔法结束后再调用会抛 `InvalidOperationException` |
| `PlayEffect(key, position)` | 在地图坐标播放一次粒子或时间线。`key` 可以是原版的粒子名、时间线名，也可以是 `.ceffect` 里登记的 key，见 [自定义粒子特效](../Particles/README.md)。时间线还会收到 `tx`、`ty` 两个变量，值就是 `position`。key 不存在或没有地图时返回 `false`；只有粒子会因特效容器满而返回 `false`，时间线没有这个限制 |
| `PlayEffect(key, request)` | 同上，位置由 `EffectPlayRequest` 给：时间线按 request 的位置或跟随目标、层和变量播放；单粒子没有变量、也不跟随，只用 request 的坐标和层。`request` 为 `null` 时返回 `false`。request 的写法见 [自定义粒子特效](../Particles/README.md) |
| `PlayBombExplosion(position, radius)` | 播放原版手雷的爆炸效果（时间线 `itembomb_explode`），`radius`（格，与 `Self.Explode` 相同）决定爆炸大小。只播效果，不造成伤害，伤害用 `Self.Explode`。`radius` 不大于 0 或没有地图时返回 `false` |

### MagicObject

一个地图坐标下的对象，挂着图片和精灵表动画。

| 成员 | 作用 |
| --- | --- |
| `Position` | 地图坐标 |
| `Velocity` | 每帧位移。对象不会自己移动，调用 `Advance(clock)` 推进一步 |
| `Rotation` | 旋转，弧度 |
| `Scale` | 等比缩放 |
| `Active` | 关掉后不绘制，挂载项保留 |
| `IsDisposed` | 是否已释放 |
| `Advance(clock)` | 按 `Velocity` 推进一个 Tick 的位移 |
| `AttachImage(...)` | 挂一张静态图，返回 `MagicImageHandle` |
| `AttachAnimation(animationId)` | 挂一个已登记的精灵表动画，返回 `MagicAnimationHandle` |
| `Dispose()` | 提前释放。魔法结束时会自动释放，不必手动调用 |

挂载项的公共属性在 `MagicVisualHandle` 上：`Offset`（像素，相对对象原点，Y 向上）、`Opacity`、`Visible`、`Order`，可以 `Dispose()`。`MagicImageHandle` 另有 `TintArgb`、`PixelScale`、`FlipX`；`MagicAnimationHandle` 另有 `Playing`、`Loop`、`IsFinished`、`TintArgb` 和 `Restart()`。

### 图片和动画

`AttachImage` 有两种写法：

```csharp
missile.AttachImage("effects/fireball.png");       // 模组 Res 目录下的相对路径，带扩展名
missile.AttachImage("othermod:shared/spark.png");  // 借用别的模组的 Res 图片
missile.AttachImage(MagicImages.Missile);          // [CLResource] 标的 XX.MImage 字段
```

不带前缀的相对路径自动对应声明这条魔法的模组的 Res 目录，不用自己挂载。带前缀的按 `CLAPI.Res.For("othermod")` 取，那个模组要自己挂载过（比如在它的 Awake 里 `CLAPI.Res.For("othermod").MountDefault()`）。动画规格里的图片路径规则相同。

精灵表动画（Animation）要先登记，再按 id 挂载。动画的帧用这次施法的 `Clock` 推进，时停时一起停。粒子特效（`MagicApi.PlayEffect`，播放 `.ceffect` 或原版的粒子、时间线）是另一套东西：不挂在对象上，也没有精灵表和帧，两者不要混用。

```csharp
MagicAPI.RegisterAnimation("mymod.spark", new MagicAnimationSpec("effects/spark.png")
{
    Columns = 4,
    Rows = 2,
    FramesPerStep = 2f,
});

MagicAnimationHandle spark = missile.AttachAnimation("mymod.spark");
```

`MagicAnimationSpec` 的属性：

| 属性 | 含义 |
| --- | --- |
| `TextureResourceId` | 构造参数，精灵表的图片 id，写法同 `AttachImage` |
| `Columns`、`Rows` | 精灵表的列数、行数，默认 1 |
| `FrameCount` | 实际帧数，0 表示 `Columns` × `Rows` |
| `FramesPerStep` | 每帧持续的游戏帧数，默认 2 |
| `Loop` | 是否循环，默认 `true` |
| `TintArgb` | ARGB 染色，默认 `0xFFFFFFFF`（不染色） |
| `PixelScale` | 一个纹理像素画成多少像素，默认 1 |
| `OffsetX`、`OffsetY` | 相对对象原点的偏移（像素，Y 向上） |

`AttachAnimation` 找不到 id 时抛 `MagicResourceException`，这次施法随之结束。登记要在施法前完成，一般放在模组启动时。同一个 id 再次登记时，后登记的覆盖前一个，并记一条警告。

## 授予玩家

自定义魔法注册后玩家不会自动学会，要在代码里授予。`CradleLoader.Magic.MagicAPI`：

| 成员 | 作用 |
| --- | --- |
| `IsRegistered(magicId)` | 注册成功没有。注册失败的魔法返回 `false` |
| `GetDefinition(magicId)` | 静态定义，未注册时为 `null` |
| `GetNumericId(magicId)` | CradleLoader 分配的数字（`MGKIND`），未注册时为 0。存档里存的就是它 |
| `IsGranted(magicId)` | 玩家是否已学会 |
| `Grant(magicId, maxGrade = 0)` | 让玩家学会。玩家不在场或魔法未注册时返回 `false`。第一次学会时品质为 `maxGrade`；已学会时再次调用，品质加 1，但不低于 `maxGrade` |
| `Revoke(magicId)` | 收回 |
| `RegisterAnimation(animationId, spec)` | 登记精灵表动画，见上 |

```csharp
using CradleLoader.Magic;

MagicAPI.Grant(HomingMissile.Id);
```

## 例子：追踪导弹

`HomingMissile.cmagic`：

```xml
<?xml version="1.0" encoding="utf-8"?>
<Magic Version="1" Id="cltest.homing_missile" Name="Test Homing Missile" Description="A small missile that flies to the nearest enemy and explodes." Icon="">
  <Base MpCost="20" CastTime="25" MpCrystalizeRatio="0.45" NeutralCrystalizeRatio="0.25" PrepareTime="7" ManaDrainLock="45" ProjectilePower="100" ShotgunRatio="2" SuperArmorTiredTime="10" />
  <Properties>
    <Property Name="Damage" Type="Int" Value="60" />
    <Property Name="Radius" Type="Float" Value="2.5" />
    <Property Name="Speed" Type="Float" Value="0.25" />
    <Property Name="Range" Type="Float" Value="20" />
    <Property Name="Life" Type="Int" Value="240" />
  </Properties>
</Magic>
```

`HomingMissile.cmagic.cs` 里的 `RunAsync`（去掉了测试用的计数）：

```csharp
using System.Threading;
using System.Threading.Tasks;
using CradleLoader.Magic.Runtime;
using UnityEngine;

namespace CLTest.Magic
{
    public sealed partial class HomingMissile
    {
        private async Task RunAsync(
            MagicRuntimeContext context,
            CancellationToken cancellationToken)
        {
            MagicObject missile = context.Magic.CreateObject();
            missile.AttachImage(MagicImages.Missile);
            Vector2 position = context.Self.Position;
            missile.Position = position;

            // 先朝施法方向飞，每帧往最近的敌人拐一点；撞上或者飞满 Life 帧就爆炸。
            Vector2 velocity = new Vector2(context.Self.IsFacingRight ? Speed : -Speed, 0f);
            nel.NelEnemy target = null;
            for (int frame = 0; frame < Life; frame++)
            {
                if (target == null || !target.is_alive)
                {
                    target = context.World.FindNearestEnemy(position, Range);
                }

                if (target != null)
                {
                    Vector2 toTarget = new Vector2(target.x, target.y) - position;
                    if (toTarget.magnitude < 0.6f)
                    {
                        break;
                    }

                    velocity = Vector2.Lerp(velocity, toTarget.normalized * Speed, 0.12f);
                }

                position += velocity * context.Clock.DeltaFrames;
                context.Self.Position = position;
                missile.Position = position;
                await context.NextTickAsync(cancellationToken);
            }

            missile.Dispose();
            context.Self.Explode(position, Radius, Damage);
            context.Magic.PlayBombExplosion(position, Radius);
        }
    }
}
```

`Damage`、`Radius`、`Speed`、`Range`、`Life` 是生成的静态属性。图片 `missile.png` 放在模组 `Res/magic/` 下，由 `MagicImages.Missile` 字段（`[CLResourceFolder("magic")]` 的类里标 `[CLResource("missile.png")]`）取到。
