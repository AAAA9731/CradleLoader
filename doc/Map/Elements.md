# 自定义地图原件

模组可以定义自己的地图原件：地图里的标记点 key 以模组登记的前缀开头，进图时就由模组的类运行。原件的外观用 `.pxl` 动画（`PxlsCharacterHandle`），可以有调查、进出和逐帧逻辑，运行态通过剧情标记保存。

## 定义一个原件

继承 `MapElement`，标 `[CLMapElement]`。类需要 `public` 无参构造。

```csharp
using CradleLoader.Map.Elements;
using CradleLoader.Res;
using CradleLoader.Res.Pxls;

[CLResourceFolder("pics")]
internal static class ElementPics
{
    [CLResource("lever")]
    public static PxlsCharacterHandle Lever;
}

[CLMapElement("Lever", DisplayName = "拉杆", Category = "机关")]
public sealed class Lever : MapElement
{
    private bool on;

    protected override void OnEnter()
    {
        on = GetStoryFlag("on") != 0;
        SetAppearance(ElementPics.Lever, on ? "on" : "off", loop: false);
    }

    protected override bool Checkable => true;

    protected override void OnCheck()
    {
        on = !on;
        SetStoryFlag("on", on ? 1 : 0);
        PlayPose(on ? "on" : "off", loop: false);
    }
}
```

地图里 key 为 `Lever`、`Lever_east` 之类的标记点建成这个原件。`Leverage` 不匹配（前缀后面必须是 `_` 或结束）。

## 前缀

- 只含字母、数字、下划线，不以 `Exit` 开头。
- 不能与原版前缀冲突（如 `Breakable`、`Treasure`、`Decline`、`Focus`、`start`、`Ev_`）。判定偏保守：完全相同、一方是另一方加 `_` 后的前缀，或对 `SmnC_`、`FishPond` 这类原版按字符串前缀判定的前缀，只要字符串前缀相互包含就冲突。
- 两个模组的前缀不能互相覆盖（`Foo` 与 `Foo_Bar` 不能同时登记）。
- 前缀对所有地图生效，包括原版地图：原版地图里恰好以这个前缀开头的普通标记点也会建成这个原件。前缀里带上模组名（如 `MyModLever`）就不会撞上。
- 不合格的类记一条错误日志并跳过，日志里有类名和模组名。

## 生命周期

| 回调 | 时机 |
|---|---|
| 参数填入 | 进图前。标记点说明里的同名键按类型转换后写入 `[CLElementParam]` 属性 |
| `OnEnter` | 进图。之后建调查事件，并开始逐帧 |
| `OnUpdate(ts)` | 地图活动时每帧。`ts` 单位与 `Map2d.TS` 相同，1 为 1/60 秒的一帧 |
| `OnPlayerEnter` / `OnPlayerExit` | 玩家碰撞框与原件矩形开始相交 / 不再相交。进图时已在矩形里，下一帧触发 `OnPlayerEnter` |
| `OnCheck` | 玩家在原件上按调查键。在原版事件里执行 |
| `OnActivate` / `OnDeactivate` | 脚本或谜题调用标记点的 `activate()` / `deactivate()` |
| `OnLeave` | 离图。离图时不调用 `OnPlayerExit` |

`OnEnter` 之后才取 `CheckDescription`，所以可以在 `OnEnter` 里决定提示文字。`CheckDescription` 按原版 `check_desc_name` 解析：TX 键优先，找不到时按原文显示。

一个回调抛出的异常只记录，不影响其它原件，也不影响同一个原件的其它回调。

## 参数

```csharp
[CLMapElement("Platform")]
public sealed class Platform : MapElement
{
    [CLElementParam("speed")]
    public float Speed { get; set; } = 1f;

    [CLElementParam("dir")]
    public int Dir { get; set; }
}
```

标记点说明写 `speed 2.5 dir 1`。支持 `string`、`int`、`float`、`bool`（`1`/`0`/`true`/`false`）和枚举。转换失败时记警告，保留属性的原值。同一个键取第一个值。

## 外观

- `SetAppearance(handle, pose, loop)`：显示姿势动画。资源未就绪时等就绪后再显示。
- `PlayPose(pose, loop)`：切换到同一资源里的另一个姿势。
- `IsPoseFinished`：非循环姿势播完。
- `ClearAppearance()`：停止显示。
- `AppearanceOffset`（像素）、`Flip`（左右镜像）。

帧时长取 `.pxl` 里每帧的时长（1/60 秒为单位），播放规则与原版 `BasicAnimator` 相同：循环姿势从 `loop_to` 帧回绕。外观取姿势里第一个非空的序列（通常是朝左的序列），朝向用 `Flip` 镜像。

## 剧情标记

`GetStoryFlag(name)` / `SetStoryFlag(name, value)` 读写剧情标记（原版 SF，和 `CLAPI.Game.Progress.GetStoryFlag` 是同一张表），值为 0..255；`SetStoryFlag` 的值超出时抛 `ArgumentOutOfRangeException`，不写入。键自动加前缀：

```
CLE_<Prefix>_<地图key>_<标记点key>_<name>
```

例如 `Lever` 在 `forest_a` 的 `Lever_east` 上写 `SetStoryFlag("on", 1)`，存档键为 `CLE_Lever_forest_a_Lever_east_on`。原件的状态应写在剧情标记里，对象本身不保存。进图时从剧情标记恢复（如上面的 `OnEnter`）。

## 调查事件

`Checkable` 为 `true` 时，进图后原件建一个调查事件，范围是标记点的矩形。玩家在范围内按调查键，调用 `OnCheck`。事件在离图时移除。

## 执行原版脚本

`Run(script)` 在原版事件里执行一段脚本，每行一条命令。脚本作为新事件插到事件队列最前：正在执行的事件（比如调查事件）一结束就执行它，排在其它已排队的事件之前。

```csharp
protected override void OnCheck()
{
    Run("CHANGE_EVENT CL_LEVER_DONE");
}
```

## 性能

- `OnUpdate` 每帧调用，只做必要的计算。
- 外观的帧推进在框架里完成，`OnUpdate` 里不需要推进动画。
