# 事件增强

给原版事件脚本（`.cmd`）加命令。不是新的脚本语言：原版的写法、变量、标签和原版命令都照旧，这里只多出三条内置命令，以及模组登记新命令的入口。

## 事件脚本从哪来

- 原版事件：`evt/<名字>.cmd`；原版地图脚本：`m2d/<地图key>.cmd`。
- `.cmap` 里 `<script>` 的内容，CradleLoader 编译地图时写到 `m2d/<地图key>.cmd`，进图时读取。

增强的命令写在这些脚本里，和原版命令一样书写。

## 内置命令

### TX_LOAD

用 tx*.txt 格式的文本覆盖游戏文本。正文由 `<<<` 开始的 heredoc 给出，到单独一行 `EOF;` 为止。

```
TX_LOAD <<<EOF
&&my_key 单行文本
/* ___ my_long ___ */
多行文本第一行
多行文本第二行
EOF;
TX_BOARD my_key
```

- 第三个词是语言 key，省略或写 `*` 时写入全部语言：`TX_LOAD <<<EOF zh`。
- 覆盖在游戏会话内有效。新游戏和读档时清除覆盖，恢复原文。
- 同一段正文重复执行不会叠加。

### PIC_LOAD

把模组素材登记成原版图片，之后用 `PIC` 显示。

```
PIC_LOAD <id> <ModId>/<路径> [origin_x origin_y]
PIC &1 <id>
```

- `<ModId>/<路径>` 是模组素材的 id，例如 `MyMod/pics/x`。路径可以省略扩展名。
- 模组要先挂载素材目录：`CLAPI.Res.For("MyMod").MountDefault();`。挂载必须写在模组自己的代码里。
- `origin_x origin_y` 可选，是这张图的原点偏移，对应原版图层的 x、y。
- `<id>` 不能与原版图片重名。同一个 `<id>` 再次执行时换成新图。

### CL_RECIPE_UNLOCK

让玩家学会一条模组配方（放一本配方书进贵重品栏，不弹获得提示）。详见 [自定义合成配方](../Crafting/README.md) 的"事件命令"一节。

```
CL_RECIPE_UNLOCK <配方 key>
```

- 配方 key 是 `CLAPI.Crafting.KeyOf(modId, recipeId)` 的结果（模组配方形如 `my_mod__apple_pie`），或原版配方的 key。
- 配方不存在、或世界没开始时写一条警告到事件日志。已经学会的不算错。

## 模组登记命令

### 标注方法

```csharp
using CradleLoader;
using CradleLoader.Events;

public static class MyMod
{
    [CLEventCommand("MYMOD_SAY")]
    public static EventCommandResult Say(string[] args)
    {
        if (args.Length == 0)
        {
            return EventCommandResult.Error;
        }

        CLAPI.DevConsole.Print(string.Join(" ", args));
        return EventCommandResult.Done;
    }
}
```

脚本里写 `MYMOD_SAY 你好 世界`，处理器收到 `args = { "你好", "世界" }`。

### 代码登记

```csharp
CLAPI.Events.RegisterCommand("MYMOD_SAY", args => EventCommandResult.Done);
```

`RegisterCommand` 返回 `bool`，登记失败（与原版或内置命令同名，或已被登记）时返回 `false` 并记错误日志。名字为空或含 A-Z、0-9、下划线以外的字符时抛 `ArgumentException`。

### 规则

- 标注方法必须是 `public static EventCommandResult 方法名(string[] args)`。签名不对、非 `public static` 或是泛型方法的，启动时记错误日志（写出方法全名）后跳过。
- 模组程序集只在 CradleLoader 启动时扫描一次。之后才加载的程序集里的标注方法不会登记，代码登记不受此限。
- 命令名不分大小写，内部按大写保存。只能用 A-Z、0-9、下划线，不能与原版或内置命令同名，也不能与其它模组的命令重名。
- 参数是命令名之后的部分，和原版命令拿到的一样：空格、tab、逗号都是分隔符，`$变量` 会先换成值，`//` 之后是注释。
- 处理器的返回值决定脚本接下来怎么走：

| 返回值 | 含义 |
| --- | --- |
| `Done` | 已处理，脚本继续下一行。 |
| `NotHandled` | 不处理，交回原版。原版也不认时按未知命令报错。 |
| `Wait` | 脚本停在这一行，之后原版事件循环反复再调处理器（大约每帧一次，第一次重试可能和首次执行在同一帧），直到返回其它值，然后脚本继续下一行。要按时间等，自己记时间或帧数。等待中返回 `NotHandled` 也是继续下一行（这时已经不能交回原版）。 |
| `Error` | 记一条错误日志，写出命令名和参数，脚本继续下一行。 |

- 处理器抛出的异常交给 `CLAPI.Errors` 上报，按 `Error` 处理，脚本不会中断。

## 限制

- 命令挂在原版地图事件的监听器（`NelM2DEventListener`）上，只在它处理的事件里生效。
- 处理器只拿到字符串参数，数字要自己解析。
- 没有预读阶段：模组命令只在脚本运行到该行时执行，不会提前执行。`TX_LOAD` 和 `PIC_LOAD` 例外，它们在预读阶段也会处理。
- 保留名单来自原版反编译代码中事件命令的 case 标签，取 0.29 和 0.30 的并集。原版新增的命令如果不在名单里，模组可能与之同名。
- 0.29 和 0.30 使用同一套代码，挂钩的方法签名两版相同。
