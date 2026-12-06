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
       Icon="Icons.GlowBerry" Color="" Price="30" StackLimit="10" Category="FRUIT" OnUse="true" />
```

| 属性 | 含义 |
| --- | --- |
| `Kind` | 物品种类：`Item`（默认）、`Staff`（魔法杖）、`Grenade`（手雷）、`Chest`（宝箱）或 `Food`（食物），见下 |
| `Price` | 价格，≥ 0 |
| `StackLimit` | 一格最多叠几个，≥ 1 |
| `Category` | 原版 `NelItem.CATEG` 的标志名，用 `\|` 连，如 `TOOL\|FRUIT`；`OTHER` 或空表示没有分类。拼错的名字原版会忽略。影响背包分组和不填 Icon 时的默认图标。下面这些标志不用手填，写了会被去掉：`CURE_HP`、`CURE_MP`、`CURE_EP`、`CURE_MP_CRACK`、`SER_APPLY`、`SER_CURE`（由 `Use` 效果设置）、`BOMB`（`Kind="Grenade"` 时设置）、`BOTTLE`、`FOOD`（`Kind="Food"` 时设置） |
| `Color` | 图标颜色 `#RRGGBB` 或 `#AARRGGBB`。原版物品图标是单色剪影，空着时按图标编号用原版的颜色；Res 里的图空着时按原色显示 |
| `OnUse` | 是否有使用回调，见下；手雷用 `OnExplode`，见手雷一节；食物用 `OnEat`，见食物一节 |

`Use` 和 `Cooking` 是可选的子元素，写了才生效。效果直接用原版物品表的数值和状态，作者不用写代码：

```xml
<CItem Version="1" Id="mymod.milk" NameKey="Milk" Price="20" StackLimit="10" Category="">
  <Use HP="18" MP="3" EP="25" GradeMultiplier="3.9" />
</CItem>
```

`Use` 的属性，数值都是整数，可以为负：

| 属性 | 含义 |
| --- | --- |
| `HP` | 回复 HP；负数减少 HP |
| `MPCrack` | 修复 MP 槽的裂痕 |
| `MP` | 回复 MP；负数消耗 MP |
| `EP` | 提高 EP；负数降低 EP |
| `Cure` | 解除的状态，用 `\|` 连，状态名见下 |
| `Apply` | 施加的状态，写法同 `Cure` |
| `ApplyLevel` | 施加状态的强度，默认 1，只在写了 `Apply` 时有效 |
| `GradeMultiplier` | 最高品质（grade 4）时的倍率，≥ 0，默认 3。每个数值在品质 0 时为 ×1，随品质线性增加到这个倍率 |

`Cure` 和 `Apply` 的状态名：`CONFUSE`（Confusion）、`POISON`（Poison）、`PARALYSIS`（Paralysis）、`BURNED`（Burning）、`SHIELD_BREAK`（Shield Break）、`SLEEP`（Sleep）、`JAMMING`（Empty-headed）、`FROZEN`（Frozen）、`DRUNK`（Woozy）、`STONE`（Stiff）、`WEB_TRAPPED`（Sticky）、`ATK_UP`（Attack up）、`DEF_UP`（Defense up）、`ATK_DOWN`（Attack down）、`DEF_DOWN`（Defense down）、`SEXERCISE`（Aroused）。

`Cooking` 的属性：

| 属性 | 含义 |
| --- | --- |
| `Type` | 食材类型，空着就不是食材。可选 `WHEAT`（Grains）、`VEGI`（Vegetable）、`MEAT`（Meat）、`FISH`（Seafood）、`FRUIT`（Fruit）、`MUSH`（Mushroom）、`EGG`（Egg）、`WATER`（Water）、`FLOWER`（Flower）、`SEASONING`（Seasoning）、`HERB`（Herb）、`OTHER`（Other）、`CRAFTMATERIAL`（Crafting）、`JEWEL`（Minerals）、`ENEMY`（Monster drop）、`CUSHION`（Cushioning）、`BEAN`（Bean）、`MILK`（Milk） |
| `Fullness` | 用它做的菜带来的饱腹度，≥ 0，默认 1 |
| `Effects` | 做出的菜带的效果，格式 `EFFECT:power`，用 `\|` 连，如 `MAXHP:45\|ATK_MAGIC:40`。power 是 0–1000 的整数 |

`Effects` 的效果名：`MAXHP`、`MAXMP`、`MANA_NEUTRAL`、`SHIELD_ENPOWER`、`ATK`、`ATK_MAGIC`、`ATK_MAGIC_OVERSPELL`、`PUNCH_DRAIN`、`EVADE_NODAM_EXTEND`、`ARREST_HPDAMAGE_REDUCE`、`ARREST_MPDAMAGE_REDUCE`、`SMOKE_RESIST`、`ARREST_ESCAPE`、`FIRE_DAMAGE_REDUCE`、`ELEC_DAMAGE_REDUCE`、`SER_FAST`、`SINK_REDUCE`、`CHANT_SPEED_OVERHOLD`、`REEL_SPEED`、`SER_RESIST`、`LOST_MP_WHEN_CHANTING`、`CHANT_SPEED`、`MP_GAZE_RESIST`、`FROZEN_DAMAGE_REDUCE`、`SLEEP_RESIST`、`ITEMDROP_RATIO`。

有 `Use` 的物品不写 `OnUse` 也能使用；开着 `OnUse` 时，回调在游戏的效果之后执行。有 `Cooking` 时，原版的料理配方可以用这个物品作食材，做出的菜带上 `Effects` 的效果。

#### 法杖

`Kind="Staff"` 的物品是魔法杖，进入原版的法杖表，和游戏里的杖一样可以装备。法杖不用 `Category`、`Use`、`Cooking`、`OnUse`（杖只能装备，不能使用）。

```xml
<CItem Version="1" Id="mymod.ember_staff" Kind="Staff" NameKey="Ember Staff" Price="200" StackLimit="1" Category="" OnUse="false">
  <Staff Color="#FF8A3D" HeadX="10" HeadY="0" GlowPath="M0,-11 L11,0 L0,11 L-11,0 Z" Look="" NearPower="1 1.8" CastSpeed="1 1.1" />
</CItem>
```

`<Staff>` 的属性：

| 属性 | 含义 |
| --- | --- |
| `Color` | 充能满时法杖头光效的颜色，`#RRGGBB` 或 `#AARRGGBB`，默认 `#BAF4FF`（原版的淡青色）。默认颜色且不写 `GlowPath` 时，光效与原版一样。挥杖施法时的拖尾也用这个颜色（默认颜色时同默认杖） |
| `HeadX` | 光效和魔法发出的位置，沿杖身，像素，+ 向杖尖，默认 0 |
| `HeadY` | 光效和魔法发出的位置，垂直于杖身，像素，法杖平放、杖头在左时 + 向图片下方，默认 0 |
| `GlowPath` | 光效的形状，替换圆形光球，见下；空着是原版的圆形光效 |
| `Look` | 法杖图片的 Res 图片 id，尺寸和格式见下；空着是默认法杖的外观 |

`Look` 的图是一张 411×188 的模板：3 列 4 行，每格 137×47，每格画杖的一个图层。默认杖有 11 层（m 和 b2 各有一张 `_dark` 暗色层），按 AAImg 顺序放进格子，剩下一格不用。默认法杖画在格子正中，格子里多出来的空白可以画更大的杖头。模板的参考图标出了各格对应的图层。CradleToolkit 的法杖编辑器有 Download template 和 Upload picture 两个按钮。尺寸不对时用默认外观，并在日志里警告。

数值属性写一个数或两个数：两个数分别是品质 0 和品质 4 的值，写一个数时各品质相同。`<Staff>` 省略时数值用下表的默认值；写了 `<Staff>` 时，没写的数值属性是 ×1。

| 属性 | 游戏里的名字 | 默认值 | 高级 |
| --- | --- | --- | --- |
| `NearPower` | Short-range | `1 1.4` | |
| `FarPower` | Long-range | `1 1.6` | |
| `NearReach` | Reach | `1` | |
| `NearPunchSpeed` | Swing speed | ×1 | |
| `CastSpeed` | Cast speed | `1 1.24` | |
| `LockonPower` | Lock on | `1 1.4` | |
| `Stability` | Retention | `1 1.52` | |
| `MpUseRatio` | Efficiency | `1 1.2` | |
| `Neutral` | Balance | `1 1.2` | |
| `NearShotgunPower` | Shotgun power | `1 1.4` | 是 |
| `ManaSplashRatio` | Mana scatter | ×1 | 是 |
| `DrainAfterLock` | Mana absorb lock | `1 1.5` | 是 |
| `CastSpeedOverhold` | Cast speed when MP is depleted | ×1 | 是 |
| `MagicPrepareSpeed` | Spell wind-up speed | ×1 | 是 |

`GlowPath` 是充能满时光效的形状，替换原版的圆形光球。路径是 SVG 式的，坐标是相对法杖头（0,0）的像素，y 向下。命令有 `M m L l H h V v C c Q q Z z`（小写为相对坐标），数字用逗号或空格分开，必须以 `M` 或 `m` 开头。每个子路径按扇形从 0,0 填充，所以图形要围住 0,0。原版光球的半径约 11 像素。形状不随法杖转动，周围的电弧火花照常出现。`M0,-11 L11,0 L0,11 L-11,0 Z` 是半径 11 像素的菱形。

#### 手雷

`Kind="Grenade"` 的物品是手雷，像原版手雷一样投掷。不用 `Category`、`Use`、`Cooking`、`OnUse`。

```xml
<CItem Version="1" Id="mymod.frost_bomb" Kind="Grenade" NameKey="Frost Bomb" Price="80" StackLimit="10" OnExplode="true">
  <Grenade Type="Stun" Damage="40 90" MpDamage="0" Radius="5" Color="#7FD8FF" />
</CItem>
```

`<Grenade>` 的属性：

| 属性 | 含义 |
| --- | --- |
| `Type` | 原版的三种手雷之一，见下表，默认 `Fire` |
| `Damage` | HP 伤害，写法同法杖的数值属性，省略时用该类型的默认值 |
| `MpDamage` | MP 伤害，写法同 `Damage` |
| `Radius` | 爆炸半径，单位是格，必须大于 0，写法同 `Damage` |
| `Color` | 瞄准弧线和爆炸圈的颜色，`#RRGGBB` 或 `#AARRGGBB`；空着是游戏里的颜色 |

| `Type` | 游戏里的名字 | `Damage` | `MpDamage` | `Radius` |
| --- | --- | --- | --- | --- |
| `Fire` | Grenade | `220 350` | `0` | `2.9 3.3` |
| `Stun` | Stun Grenade | `55 130` | `0` | `6.5 7.2` |
| `Magic` | Magic Grenade | `7 15` | `6 17` | `4.5 5.8` |

`Damage`、`MpDamage`、`Radius` 写一个数或两个数：两个数分别是品质 0 和品质 4 的值，写一个数时各品质相同。

`OnExplode="true"` 开启爆炸回调，代码写在 `.citem.cs` 里，每颗手雷爆炸时调用一次：

```csharp
using CradleLoader.Addons.Runtime;

namespace MyMod
{
    public sealed partial class FrostBomb
    {
        private void OnExplode(IGrenadeExplosion explosion)
        {
            // explosion.ItemId、explosion.Grade（品质 0–4）、explosion.X、explosion.Y（地图坐标）、explosion.Radius（格）
        }
    }
}
```

#### 宝箱

`Kind="Chest"` 的物品是宝箱，在物品菜单里打开，和原版的宝箱一样。每次开箱，从 `Prizes` 里随机选出一行，得到那一件奖品。不用 `Icon`、`StackLimit`、`Use`、`Cooking`，也不写代码。

```xml
<CItem Version="1" Id="mymod.lucky_box" Kind="Chest" NameKey="Lucky Box" Price="50">
  <Chest Rare="true" Color="#C8A060" Prizes="fruit_apple0:2:0:3|mymod.berry:1:2:1" />
</CItem>
```

`<Chest>` 的属性：

| 属性 | 含义 |
| --- | --- |
| `Rare` | 是否是闪闪发光的宝箱，默认 `false` |
| `Color` | 宝箱的颜色，`#RRGGBB` 或 `#AARRGGBB`，默认 `#C8A060` |
| `Prizes` | 奖品表，至少一行 |

`Prizes` 的写法是 `item:count:grade:weight`，各行之间用 `|` 连，后面的部分可以省略：

- `item`：游戏物品的 key（如 `fruit_apple0`），或 Addons 物品的 id（如 `mymod.berry`）。只用字母、数字、`_`、`.`、`-`。
- `count`：个数，1–99，默认 1。
- `grade`：品质，0–4，默认 0。
- `weight`：权重，1–99，默认 1。权重是这一行在奖品表里重复的行数：权重 3 的行被抽到的机会是权重 1 的行的三倍。

#### 食物

`Kind="Food"` 的物品是食物。吃下去或喝下去，效果经过原版的胃结算，和原版的料理一样。不用 `Category`、`Use`、`Cooking`，回调用 `OnEat`。

```xml
<CItem Version="1" Id="mymod.ember_stew" Kind="Food" NameKey="Ember Stew" Price="60" StackLimit="5" OnEat="true">
  <Food Fullness="6" Effects="MAXHP:20|ATK:30" Drink="false" EdibleInBattle="true" Rots="true" DigestRate="1" />
</CItem>
```

`<Food>` 的属性：

| 属性 | 含义 |
| --- | --- |
| `Fullness` | 吃下后填进胃的量，1–28，满胃是 28，默认 4 |
| `Effects` | 这道食物的效果，格式 `NAME:level`，用 `\|` 连。level 是 -100 到 100 的整数，是这道菜的最终效果等级。默认没有效果 |
| `Drink` | 是否是饮料：喝下去而不是吃下去。需要物品栏里有空瓶子，和原版的饮料一样。默认 `false` |
| `EdibleInBattle` | 战斗中能不能吃，默认 `false`；饮料总能喝 |
| `Rots` | 是否会变质：在安全区域外的战斗之后会坏掉，放在饭盒里的除外。默认 `false` |
| `DigestRate` | 消化速度的倍数，大于 0，默认 1 |

`Effects` 的效果名和上面 `Cooking` 的 `Effects` 相同，另加 `EGG_RESIST`（Egg resistance）。品质不改变食物的效果。

`OnEat="true"` 开启进食回调，代码写在 `.citem.cs` 里，吃下或喝下时调用一次：

```csharp
using CradleLoader.Addons.Runtime;

namespace MyMod
{
    public sealed partial class EmberStew
    {
        private void OnEat(IFoodEaten food)
        {
            // food.ItemId、food.Amount（这一份进了胃的比例，0–1；胃快满时只吃进一部分）、food.Drink
        }
    }
}
```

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
| `OnUse` | 玩家真正使用物品时同步执行。游戏打开物品菜单时只探测物品能不能用，不执行 `OnUse`。返回 `Succeeded` 时原版当作用掉了（返回 1），并解锁 `ConsumeOwnerItem` 的技能；`Rejected`、`Failed` 原版返回 0。物品同时配了 `Use` 效果时，由原版效果决定这次用没用掉：原版效果生效后才执行 `OnUse`，它的返回值不再影响这次使用；原版效果没生效时不执行 `OnUse`。没有 `OnUse` 也没有 `Use` 效果的物品不能使用，所以 `ConsumeOwnerItem` 的技能要求物品能使用且使用成功（`OnUse` 返回 `Succeeded`，或有 `Use` 效果） |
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
| `EquipStaff(id, grade = 0)` | 把法杖装到玩家手上，品质 0 到 4，不经过物品栏。要已经进入游戏；id 不是法杖或品质不对时返回 false |
| `State` | `IAddonStateStore`：查插件、技能的获得和开关状态（`IsObtained`、`IsEnabled`）。模组自己的数据用 `CLAPI.Save`（`[CLSaveData]`），随存档保存 |
| `Modifiers` | `IModifierSink`：按来源登记数值修正、求值。只是各模组共用的登记表，CradleLoader 不把它接到原版数值上 |

不用 CradleToolkit 时可以手写注册：类上标 `[ItemDefinitionProvider]`（`[PluginDefinitionProvider]`、`[SkillDefinitionProvider]`），写一个静态方法 `BuildDefinition()`，用 `ItemDefinitionBuilder` 等构建并返回定义。生成的 `X.citem.g.cs` 就是这样写的，照着看即可。

`[ItemOverlayProvider]` + `ItemOverlayBuilder` 给已有物品（原版或别的模组的）挂前后行为：`IItemOverlayBehavior.BeforeUse` / `AfterUse` 在原行为前后执行，按 `Priority`、id 排序，不能阻止或替换原行为。

`[AddonModule]` 标在实现 `IAddonModule` 的类上，`Configure(AddonServiceCollection)` 里用 `AddSingleton`、`AddTransient` 登记服务，给回调所在的类注入。

## 测试

设置里打开模组控制台后，`give`、`use`、`addons`、`plugin`、`skill` 等命令能直接拿物品、装插件、学技能、触发技能。见 [模组控制台](../DevConsole/README.md)。
