# 地图事件（C#）

用 C# 写地图事件：进图时执行、按调查键时执行、踩进标记点时执行。处理器里可以跑原版事件命令（对话、等待……），读写剧情变量和剧情标记。

## 和 .cmd 怎么选

- 对话、NPC、像素动画、分支 `IF` 这类内容，写原版 `.cmd`，放在 `m2d/<地图key>.cmd`。
- 需要判断剧情标记、记住某件事已经发生、或者要用 C# 代码的逻辑，用 `[CLMapEvent]`。
- 两者可以并存。地图进入时先读 `.cmd` 正文，再接上 C# 生成的事件块。

`.cmd`（或 `.cmap` 的 `<script>`）里，事件写成"块名 + 触发 = { 正文 }"，正文要换行写，`}` 单独起一行：

```
/* ___ my_loader ___ */
load = {
TX_BOARD my_text
}
```

`load = { TX_BOARD my_text }` 写在一行是错的：原版从 `{` 之后按行找以 `}` 开头的行，同一行的 `}` 不算，会把后面的内容（包括 C# 生成的事件块）都吞掉。

## 登记

标在模组的 `public static void` 方法上，签名是 `void Name(MapEventContext e)`。启动时扫描，不需要额外调用。

```csharp
using CradleLoader.Map.Scripts;

public static class MyModMapEvents
{
    [CLMapEvent("forest_a", MapEventTrigger.Enter)]
    public static void Greet(MapEventContext e)
    {
        if (e.GetStoryFlag("MYMOD_greeted") != 0) return;
        e.SetStoryFlag("MYMOD_greeted", 1);
        e.Run("MSG mymod_greet_text");
    }

    [CLMapEvent("forest_a", MapEventTrigger.Check, "Sign_notice", CheckDescription = "EV_sign_read")]
    public static void ReadSign(MapEventContext e)
    {
        e.Run("MSG mymod_sign_text");
    }

    [CLMapEvent("forest_a", MapEventTrigger.Stand, "Plate_trap")]
    public static void TriggerTrap(MapEventContext e)
    {
        if (e.GetStoryFlag("MYMOD_trap_fired") != 0) return;
        e.SetStoryFlag("MYMOD_trap_fired", 1);
        e.Run("MSG mymod_trap_text");
    }
}
```

### 自己的 .cmap 地图：X.cmap.cs

VS 的 .cmap 编辑器里有入口：工具条 Script 组的 **C# events**（或菜单 File → C# events…）打开这张地图的 `X.cmap.cs`，没有就先建好；选中标记点时属性面板的 **Add Check event**、**Add Stand event**，不选东西时（地图属性）的 **Add Enter event**，会在里面加好方法并跳过去，已经有了就直接跳过去。

`X.cmap.cs` 和 .cmap 生成的代码是同一个 `partial` 类，地图 key 用生成的常量 `Key`，改了地图 key 不用改这个文件：

```csharp
using CradleLoader.Map.Scripts;

namespace MyMod
{
    internal static partial class Forest
    {
        // Runs when the player presses the check key inside label point "Sign_notice".
        [CLMapEvent(Key, MapEventTrigger.Check, "Sign_notice")]
        public static void OnCheck_Sign_notice(MapEventContext e)
        {
            e.Run("MSG mymod_sign_text");
        }
    }
}
```

.cmap 改文件名时，`X.cmap.cs` 跟着改名、里面的类名跟着换。改标记点的 key 时，方法上写的 key 要自己改。

代码里也可以登记，返回值撤销登记：

```csharp
IDisposable handle = MapAPI.Scripts.On("forest_a", MapEventTrigger.Stand, "Plate_trap", e => e.Run("MSG mymod_trap_text"));
handle.Dispose();
```

## 触发方式

| 值 | 对应原版 | 时机 | 标记点 |
|---|---|---|---|
| `Enter` | `load` | 每次进图 | 不填（null 或空串；写了 key 报错） |
| `Check` | `check` | 玩家在标记点区域按调查键 | 必填 |
| `Stand` | `stand` | 玩家踩进标记点区域 | 必填 |

- `lpKey` 可以写成 `层名..key`（层名只能有字母、数字和下划线，原版按这个规则找图层），只写 `key` 时取第一个匹配的标记点。
- `CheckDescription` 是调查提示文字的 key（原版 `%CHECK_DESC`），只对 `Check` 有效。
- 进图后核对标记点：在地图里找不到时，撤掉这条登记生成的事件，`MapAPI.Scripts.Bindings` 里的 `LastError` 记原因；下次进图找到了就清掉。

## MapEventContext

| 成员 | 作用 |
|---|---|
| `Run(string)` | 追加原版事件命令文本。 |
| `GetVariable(name)` / `SetVariable(name, value)` | 读写事件变量（如剧情进度 `PVV`），不带 `$`。未定义时读到 0。 |
| `GetStoryFlag(key)` / `SetStoryFlag(key, value)` | 读写剧情标记（原版 SF），和 `CLAPI.Game.Progress.GetStoryFlag` / `SetStoryFlag` 是同一张表。取值 0 到 255，`SetStoryFlag` 的值超出时抛 `ArgumentOutOfRangeException`，不写入。key 建议带模组前缀。 |
| `MapKey`、`Trigger`、`LpKey`、`Map` | 触发的地图、方式、标记点和地图对象。 |

`Run` 的文本在处理器返回后，按调用顺序拼成一段脚本执行。当前事件（执行处理器的那个）一结束就执行这段脚本，排在队列里已有的其它事件之前。处理器抛异常时，已经 `Run` 的文本不执行。`Run` 只能在处理器执行期间调用。

## 时机

- 登记和撤销在下次进图时生效。已经进入的地图不会改变。
- 生成的脚本是进图时按当时的登记算的，所以同一张地图的 `Enter` 登记每次进图都会执行一遍。
- `MapAPI.Scripts.Bindings` 返回全部登记，包括特性扫描的登记，调试页用它列出各条的命中次数和最近错误。
