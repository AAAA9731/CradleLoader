# 模组控制台

游戏内的命令控制台，给模组作者测试内容用：给物品、装插件、学技能、读写任意静态成员、执行命令文件。

## 打开

设置 → 模组设置 → 摇篮模组：

- **模组控制台**：打开后才能呼出，默认关。
- **控制台键**：呼出和关闭的键，默认 `` ` ``，可选 F1–F12、Insert。键是 `` ` `` 时，输入行有字就打出这个字，输入行为空时才关闭；Esc 总是能关闭。
- **控制台显示日志**：`BepInEx/LogOutput.log` 里哪些消息也显示在控制台里（不显示 / 错误 / 警告和错误 / 全部），默认警告和错误。

控制台盖在屏幕上半部分，标题画面和游戏里都能用。开着时游戏不接收按键，和原版输入框获得焦点时一样；游戏本身照常运行。鼠标指针开着时一直显示，关掉后恢复打开前的显示和锁定状态。

| 键 | 作用 |
| --- | --- |
| Enter | 执行 |
| Tab / Shift+Tab | 补全命令名、参数（物品 key、Addons id、枚举值）、get/set/call 的类型和成员；连按轮换 |
| ↑ ↓ | 历史命令，存在 `BepInEx/config/CradleLoader/console_history.txt` |
| PgUp / PgDn、滚轮 | 翻输出 |
| Ctrl+L | 清屏 |

参数之间用空格分隔，带空格的参数用双引号括起来（里面的引号写 `\"`）；一行写几条命令用 `;` 分隔。

## 调试窗口

控制台开着时，它下面同时出现 **Debug** 窗口，关掉控制台时一起关掉。窗口默认宽约屏幕的 60%，紧贴控制台下方；标题栏拖动，右下角拖动改大小，大小不超过屏幕。左栏列出可用的页，右边是当前页。

| 页 | 内容 |
| --- | --- |
| Game | 地图、玩家位置（格）、HP / MP / EP、状态、法杖、选中的魔法（自定义魔法标 `(custom)`）、帧数、FPS、时间倍率，以及本图还活着的敌人（最多 40 行，带 HP 和距离）。**Heal** 执行 `heal`，**Copy position** 把地图 key 和坐标复制到剪贴板 |
| Addons | 本模组登记的物品、插件、技能，按 id 过滤（最多 150 行）。物品有 **Give**，法杖另有 **Equip**（品质 0）；插件有 **Get**、**Equip**（`plugin <id> On`）、**Unequip**（`plugin <id> Off`）；技能有 **Learn**、**On**、**Off**。**Give**、插件和技能的按钮执行对应的命令，结果打印在控制台里，列表下面一行显示 `Ran: …` 或 `Failed: …`；法杖的 **Equip** 不走命令，直接装上，这一行显示 `Equipped …` 或 `Could not equip …`。没有玩家时按钮不可用 |
| Magic | 已登记的自定义魔法：Id、名字、MGKIND（只读） |
| Particles | 已加载模组登记的 `.ceffect`：按文件列出分节，在隔离的离屏画面里预览，查看源码，见 [自定义粒子特效](../Particles/README.md) |
| Map | 当前地图导出 PNG（可含角色和敌人），以及 CMap 调试：列出已加载的地图，重新载入并进入，复制 XML |

## 命令

`help` 列出全部命令（包括模组加的），`help <命令>` 看某一条的写法。

| 命令 | 作用 |
| --- | --- |
| `give <item> [count=1] [grade=0]` | 给玩家物品，和捡到一样（算作获得，触发 Addons 的"获得物品"），但不弹出拾取提示 |
| `take <item> [count=1]` | 从玩家的物品栏拿走 |
| `use <item> [grade=0]` | 像玩家那样使用物品，效果照常生效（不必在物品栏里，也不消耗） |
| `items [filter]` | 列出 key 或名字含 filter 的物品，Addons 物品显示 id |
| `addons` | 列出 Addons 的物品、插件、技能和状态 |
| `plugin <id> [Show\|Get\|Drop\|On\|Off]` | 查看、获得、丢掉、装上、卸下 Addons 插件 |
| `skill <id> [Show\|Learn\|Forget\|On\|Off\|Trigger]` | 查看、学会、忘掉、开、关 Addons 技能，或像按下触发键那样触发它 |
| `heal` | 回满 HP 和 MP，EP 清零 |
| `money [amount]` | 显示金币，或加上 amount（负数为花掉）；改动要先进游戏 |
| `flag <key> [true\|false]` | 查看或设置剧情旗标，只能设游戏版本定义的旗标 |
| `map [key]` | 显示当前地图，或直接切过去（不走转场，玩家放到地图的 start 点） |
| `get <path>` / `set <path> <value>` / `call <path> [args...]` | 读字段或属性、写字段或属性、调方法 |
| `members <path> [filter]`、`find <text>` | 列出成员、按名字找类型 |
| `run <file>` | 执行文本文件里的命令 |
| `mods`、`errors`、`log [level]`、`echo`、`clear` | 模组列表、本次运行的错误、日志档位（显示当前生效的，带参数则改成它）、打印、清屏 |

物品参数可以写原版 key、Addons 的物品 / 插件 / 技能 id（插件给插件物品，技能给技能书），或物品名字；名字只写一部分时要能唯一对上。

`give`、`take`、`use`、`heal`、`flag` 要先进游戏（读档或新游戏）；`money`、`map` 带参数时也要。

### get / set / call 的路径

类型名（全名或短名）后面接 `.成员` 和 `[下标]`，公开和非公开成员都能访问；`_` 是上一条 `get` / `call` 的结果。

```
get MTR.AItemIcon.Length
get NelItem.OData["fruit_mushroom"].price
set NelItem.OData["fruit_mushroom"].price 999
call CradleLoader.CLAPI.Game.Economy.Add Gold 100
get CLAPI.Game.World.CurrentPlayer
members _ hp
```

短名对上几个类型时优先游戏和 CradleLoader 的，仍分不出来会列出候选让你写全名。数组和列表的下标可以为负（从末尾数）。参数能写的类型：字符串、数字（整数可写 `0x`）、`bool`（true/false、on/off、yes/no、1/0）、枚举名、颜色（`#RRGGBB`）、物品，以及 `null`。

### 命令文件

`run tests.txt` 执行 `BepInEx/config/CradleLoader/tests.txt`（也可以写绝对路径），一行一条命令，`#` 开头是注释。`wait 30` 等 30 帧，`wait 1.5s` 等 1.5 秒。命令返回协程时（比如文件里又 `run` 了一个文件），等它跑完再执行下一行。

```
# 拿浆果、吃掉、看技能学会没有
give mymod.glowberry
use mymod.glowberry
wait 5
skill mymod.nightsight
```

## 模组加命令

在静态方法上标 `[CLCommand]`（`CradleLoader.DevConsole`）。用到命令时扫描还没扫过的模组程序集，之后才加载的模组下次用到时再扫。

```csharp
using CradleLoader.DevConsole;

static class MyCommands
{
    [CLCommand("mymod.spawn", Description = "Spawn slimes next to the player.")]
    static string Spawn(int count = 1, bool angry = false)
    {
        // ...
        return $"spawned {count}";
    }
}
```

- 参数按方法签名从命令行转换，类型同上；带默认值的可以不写；最后一个参数是 `params string[]` 时收下剩余的全部。
- 返回值不为 null 时打印；返回 `IEnumerator` 时当协程跑（可以 `yield return null` 等帧）。
- 抛出的异常显示成红字和调用栈。
- 命令名不分大小写，建议带模组名前缀；同名时后扫描到的覆盖前面的，日志里有警告。用 `Register` 登记的同名命令不会被覆盖，标 `[CLCommand]` 的那个被忽略（同样有警告）。

也可以用代码登记和调用：

| 成员 | 作用 |
| --- | --- |
| `CLAPI.DevConsole.Register(name, description, handler, usage)` | 登记命令，handler 拿到拆好的参数数组；`help` 里显示登记它的模组名 |
| `CLAPI.DevConsole.Execute(line)` | 执行一行命令，全部成功返回 true；控制台没打开也能用 |
| `CLAPI.DevConsole.Print` / `Warn` / `Error` | 往控制台输出一行 |
| `CLAPI.DevConsole.IsEnabled` / `IsOpen` | 设置里开了没有、窗口开着没有 |
