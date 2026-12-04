# 自定义物品、插件和技能（Addons）

模组可以往游戏里加物品、插件（原版的强化插件 Enhancer）和技能。用 CradleToolkit 写 `.citem`、`.cplugin`、`.cskill` 三种定义文件，保存时生成注册代码；玩法写在旁边的 `X.citem.cs` 这类文件里。CradleLoader 启动时扫描模组程序集里的定义，把它们装进原版的物品表、插件表和技能表。

## 定义文件

在 CradleToolkit 里：添加 → 新建项 → CradleLoader → Item / Plugin / Skill。双击打开的是表单编辑器，顶部预览游戏里的样子，每个字段下面显示校验结果。新建时 id 自动填成"项目名.文件名"。

文件是一个 XML 元素，版本号 `Version="1"`。文件名就是生成的 C# 类名（`Potion.citem` → `Potion`，`Potion.Id` 是它的 id），所以文件名要是合法的类名。

### 共同的写法

- **Id**：小写字母和数字，段之间用 `.`、`_`、`/`、`-` 分隔，至少两段，如 `mymod.potion`。存档按 id 记录，发布后不要改。
- **名字和说明**（`NameKey`/`TitleKey`、`DescriptionKey`）：直接写文字，或写 `&&key`。`&&key` 先查原版文本表，再查 CradleLoader 的文案表（含模组 `.clang`）；其它写法原样显示。名字为空时显示 id。
- **Icon**：
  - 物品和技能写原版物品图标编号（`MTR.AItemIcon` 的下标），插件写原版插件图标的帧名；
  - 或写模组 Res 里一张图的 id：项目里标了 `[CLResource]` 的 `MImage` 字段，写 `类名.字段名`（和 CUI Image 下拉里显示的一样），也可以写带命名空间的全名。`.cres` 里按 Image 读的条目就是这种字段。
  - 物品不填时按分类自动选；插件不填用第 0 帧；技能书默认 18 号图标。

Res 里的图在游戏启动时画进原版图标图集，大于原版图标的会按比例缩小（点采样）。技能还会用它画技能菜单里的大图（整数倍放大到原版大图的一半左右）；技能没有 Res 图时大图用技能书的图标。

### .citem

```xml
<CItem Version="1" Id="mymod.glowberry" NameKey="Glow Berry" DescriptionKey="&&mymod_glowberry_desc"
       Icon="Icons.GlowBerry" Color="" Price="30" StackLimit="10" Category="FOOD|FRUIT" OnUse="true" />
```

| 属性 | 含义 |
| --- | --- |
| `Price` | 价格，≥ 0 |
| `StackLimit` | 一格最多叠几个，≥ 1 |
| `Category` | 原版 `NelItem.CATEG` 的标志名，用 `\|` 连，如 `TOOL\|CURE_HP`；`OTHER` 或空表示没有分类。拼错的名字原版会忽略。影响背包分组和不填 Icon 时的默认图标 |
| `Color` | 图标颜色 `#RRGGBB` 或 `#AARRGGBB`。原版物品图标是单色剪影，空着时按图标编号用原版的颜色；Res 里的图空着时按原色显示 |
| `OnUse` | 是否有使用回调，见下 |

### .cplugin

```xml
<CPlugin Version="1" Id="mymod.feather" ItemId="mymod.glowberry" TitleKey="Feather Charm"
         DescriptionKey="" Icon="Icons.Feather" Cost="1" OnEquip="true" />
```

| 属性 | 含义 |
| --- | --- |
| `ItemId` | 所属物品的 id，要是 Addons 物品（本模组或别的模组的 `.citem`），不能是原版物品。编辑器从项目里的 `.citem` 选，别的模组的手写 id |
| `Cost` | 装上要占几个插槽，≥ 0 |
| `OnEquip` | 是否有装上回调 |

### .cskill

```xml
<CSkill Version="1" Id="mymod.nightsight" ItemId="mymod.glowberry" TitleKey="Night Sight" DescriptionKey=""
        Icon="Icons.NightBook" Unlock="ConsumeOwnerItem" Tab="Magic" TriggerKey="Ctrl+G" OnEnable="true" />
```

| 属性 | 含义 |
| --- | --- |
| `ItemId` | 所属物品的 id，同插件 |
| `Unlock` | 什么时候学会：`OwnItem` 获得物品时；`ConsumeOwnerItem` 物品使用成功时（默认）；`External` 只由代码调 `CLAddonsAPI.SetSkillObtained` |
| `Tab` | 列在技能菜单哪一页：`Attack`（默认）、`Magic`、`Defense`、`HP`、`MP`。玩家在那里用 Use 勾选开关技能 |
| `TriggerKey` | 触发键，空着就是被动技能。几个键用 `+` 连起来，如 `z+x`、`ba+z`、`Ctrl+G`。写法和录键见下 |
| `OnEnable` | 是否有开启回调 |

`TriggerKey` 的写法：

- 编辑器里点 **Trigger keys** 的框，同时按住要用的键，全部松开就录好。按 Esc 取消；框旁边的 × 清掉触发键，技能变回被动技能。
- 录键时，按下的全是游戏默认键位里的 `Z X C A S D`、左 Shift 和方向键，录成游戏按键（`z x c a s d lsh ta ba la ra`），跟随玩家的按键设置，手柄也能按。有 Ctrl、Alt 或别的键时，整组录成键盘键，如 `Ctrl+G`、`E+Q`、`Shift+F5`。
- 手写时，**游戏按键**用小写：`z x c a s d lsh`（`lsh` 是闪避键，默认左 Shift），方向是 `ta ba la ra`（上下左右）。跟随玩家的按键设置，手柄也能按。
- **键盘键**用 Input System 的键名，可以写几个：字母 `A`–`Z`，`Digit0`–`Digit9`，`F1`–`F12`，`Numpad0`–`Numpad9`、`NumpadPlus`、`NumpadMinus`、`NumpadMultiply`、`NumpadDivide`、`NumpadPeriod`、`NumpadEnter`，`Space`、`Enter`、`Tab`、`Backspace`、`Insert`、`Delete`、`Home`、`End`、`PageUp`、`PageDown`，方向键 `UpArrow`、`DownArrow`、`LeftArrow`、`RightArrow`，符号键 `Backquote`、`Minus`、`Equals`、`LeftBracket`、`RightBracket`、`Backslash`、`Semicolon`、`Quote`、`Comma`、`Period`、`Slash`。
- `Ctrl`、`Shift`、`Alt` 至少要和一个键盘键一起写，如 `Ctrl+G`、`Ctrl+Shift+F5`。按下的修饰键要和写的完全一致，多按或少按都不触发。写的顺序不限，规范写法是游戏按键、Ctrl、Shift、Alt、键盘键。
- 两类可以混用，如 `ba+Ctrl+G`。大小写有区别：`a` 是游戏按键 A，`A` 是键盘的 A 键。
- 组合里的键全部按住的那一刻触发一次，按住不放不会连续触发。游戏按键触发时，游戏原有的动作照常执行。
- 编辑器在触发键下面列出这组键在游戏里还会做什么（默认键位），比如 `z+x` 会提示和原版的 Burst（按住 X+Z）、攻击、魔法重复。
- 技能菜单的操作说明栏用游戏的按键图标显示游戏按键，键盘键写成文字：`z+x` 显示为按键图标，`Ctrl+G` 显示为 `Ctrl+G`。

插件、技能没选所属物品时只生成 `Id` 常量，不注册，错误列表里给警告。运行时找不到所属物品的插件和技能、id 重复的定义、写错的定义都会记错误并跳过，不影响其它定义。

### 改名和文件名

- 改定义文件的名字时，CradleToolkit 同时改名旁边的 `X.citem.cs`（`.cplugin.cs`、`.cskill.cs` 同理）和里面的类名。
- 同一个文件夹里两个定义文件同名（如 `Charm.citem` 和 `Charm.cplugin`）是错误，两个文件生成同名的类。
- 文件名不能是 C# 关键字，也不能是成员名（如 `Id`、`OnUse`），否则是错误。
- 缺少回调文件或回调方法，或回调文件的命名空间和定义文件不一致，CradleToolkit 的错误列表会报错。

## 回调

编辑器里点 **Add OnUse**（插件是 OnEquip，技能是 OnEnable）：定义文件里打开开关，在定义文件旁边建 `Potion.citem.cs`（挂在定义文件下面），补好空方法并跳过去。之后按钮变成 **Go to OnUse**；旁边的 × 只关开关，代码留着。技能有触发键时还有 **Go to OnTrigger**。

```csharp
using CradleLoader.Addons.Runtime;

namespace MyMod
{
    public sealed partial class GlowBerry
    {
        private ItemUseResult OnUse(IItemUseContext context)
        {
            // context.ItemId、context.Grade（品质 0–4）
            return ItemUseResult.Succeeded;
        }
    }

    public sealed partial class FeatherCharm
    {
        private readonly IAddonStateStore state;

        // 要服务就写构造函数，由 Addons 注入。
        public FeatherCharm(IAddonStateStore state) => this.state = state;

        private void OnEquip(IPluginContext context, IBehaviorLifetime lifetime)
        {
            lifetime.Track(StartGlowing());   // 卸下、换存档时 Dispose
        }
    }

    public sealed partial class NightSight
    {
        private void OnEnable(ISkillContext context, IBehaviorLifetime lifetime) { }

        private void OnTrigger(ISkillContext context) { }
    }
}
```

| 回调 | 什么时候调 |
| --- | --- |
| `OnUse` | 玩家真正使用物品时同步执行。游戏打开物品菜单时只探测物品能不能用，不执行 `OnUse`。返回 `Succeeded` 时原版当作用掉了（返回 1），并解锁 `ConsumeOwnerItem` 的技能；`Rejected`、`Failed` 原版返回 0。没有 `OnUse` 的物品不能使用，所以 `ConsumeOwnerItem` 的技能要求物品有 `OnUse` 并返回 `Succeeded` |
| `OnEquip` | 插件装上时，以及读档、开新游戏后插件还装着时。卸下或换存档时 lifetime 释放 |
| `OnEnable` | 技能开着时（学会且勾着 Use），以及读档、开新游戏后。关掉、忘掉或换存档时 lifetime 释放 |
| `OnTrigger` | 技能开着、触发键的键全部按住的那一刻。玩家要能操作角色：有存档、没开菜单和界面、不在演出里；控制台打字时不算 |

- 回调所在的类每次进入游戏（读档或新游戏）时创建，回到标题画面时实例结束；类可以有一个公开构造函数，参数从服务里取：`IAddonStateStore`、`IModifierSink`，以及 `IAddonModule` 登记的服务；没登记的具体类会被当场构造。构造不出来时启动阶段就记错误，跳过这条定义。
- lifetime 释放时只 Dispose `Track` 过的对象，回调所在的类本身不会被 Dispose。
- 回调抛出的异常记进错误日志，只影响这一次；插件和技能开启失败后，到卸下或换存档前不再重试。
- 生成的 `X.citem.g.cs` 由保存时的生成器覆盖，不要改。定义文件不用随包发布，生成的代码编进 dll。

## 游戏里的行为

- **物品**：装进原版物品表，key 是 `cl_item_<id 转写>_<散列>`。在背包里和原版物品一样显示、堆叠、出售。
- **插件**：玩家获得所属物品（拾取、奖励等经 `NelItemManager.getItem` 的途径）时得到插件，出现在原版的插件页，装配受插槽数限制，插槽不够时装不上。
- **技能**：按 `Unlock` 学会后出现在技能菜单的 `Tab` 页并默认开着。每个技能还有一本技能书物品，使用它也会学会技能。
- **存档**：插件、技能的获得和开关状态存在 CradleLoader 的模组存档数据里（`cl.addons/state`），换存档时按新存档重建。

## 代码 API

`CradleLoader.Addons.CLAddonsAPI`：

| 成员 | 作用 |
| --- | --- |
| `IsReady`、`IsGameAdapterInstalled` | 定义扫描完了没有；已经装进原版物品表没有 |
| `Catalog` | 全部定义（含原版内容的只读镜像）：`GetItem`、`GetPlugin`、`GetSkill` 等 |
| `SetPluginObtained(id, bool)`、`SetPluginEnabled(id, bool)` | 给或拿走插件、装上或卸下。要已经进入游戏，没有游戏时返回 false 且不做任何事；装不上（没得到、插槽不够）时也返回 false |
| `SetSkillObtained(id, bool)`、`SetSkillEnabled(id, bool)` | 学会或忘掉技能、开或关。要已经进入游戏，没有游戏时返回 false 且不做任何事 |
| `TriggerSkill(id)` | 像按下触发键那样触发技能（不看玩家当前能不能操作）；技能没开或不能触发时返回 false |
| `State` | `IAddonStateStore`：查获得和开关状态，按 id 存取模组自己的数据块（`ReadPayload`、`WritePayload`、`MigratePayload`），随存档保存 |
| `Modifiers` | `IModifierSink`：按来源登记数值修正、求值。只是各模组共用的登记表，CradleLoader 不把它接到原版数值上 |

不用 CradleToolkit 时可以手写注册：类上标 `[ItemDefinitionProvider]`（`[PluginDefinitionProvider]`、`[SkillDefinitionProvider]`），写一个静态方法 `BuildDefinition()`，用 `ItemDefinitionBuilder` 等构建并返回定义。生成的 `X.citem.g.cs` 就是这样写的，照着看即可。

`[ItemOverlayProvider]` + `ItemOverlayBuilder` 给已有物品（原版或别的模组的）挂前后行为：`IItemOverlayBehavior.BeforeUse` / `AfterUse` 在原行为前后执行，按 `Priority`、id 排序，不能阻止或替换原行为。

`[AddonModule]` 标在实现 `IAddonModule` 的类上，`Configure(AddonServiceCollection)` 里用 `AddSingleton`、`AddTransient` 登记服务，给回调所在的类注入。

## 测试

设置里打开模组控制台后，`give`、`use`、`addons`、`plugin`、`skill` 等命令能直接拿物品、装插件、学技能、触发技能。见 [模组控制台](../DevConsole/README.md)。
