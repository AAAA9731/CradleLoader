# 自定义合成配方

用 `.cct` 文件（VS 里的 Craft Table 项）定义合成配方，加载器启动时读取并装进原版的配方表。原版的料理、炼金、香氛、Actihol 四类台子都能加配方。
只能新增配方，不能改原版的配方。

## 写法

在 VS 里新建 Craft Table，生成的类带 `[CLCraftTable]` 特性，类上有 `public static string Xml`，值就是 `.cct` 的原文。
下面写的是 `.cct` 本身的格式。

### 文件

根元素是 `<CraftTable>`，只有一个属性：

| 属性 | 取值 | 默认 | 说明 |
|---|---|---|---|
| `Format` | `1` | `1` | 格式版本。其它值报错。 |

根元素下只能有 `<Recipe>`，一个文件可以写任意多条。

### Recipe

| 属性 | 取值 | 默认 | 说明 |
|---|---|---|---|
| `Id` | 字母、数字和 `_` | 必填 | 配方 Id，同一模组内唯一。 |
| `Kind` | `Cook`、`Alchemy`、`Aroma`、`Actihol` | `Cook` | 台子：料理、炼金釜、香氛、Actihol 饮品。 |
| `Unlock` | `Start`、`Book` | `Book` | 怎么学会，见下文"学会"。 |
| `BookPrice` | 整数，0 以上 | `140` | 配方书的价格。 |
| `Cost` | 整数，0 以上 | `1` | 原版的 cost。 |
| `AfterPrice` | 整数，0 以上 | `20` | 原版的 after_price。 |
| `CostReduceRatio` | 数，大于 0 | `1` | 原版的 cost_reduce_ratio。 |
| `Stockable` | 整数，1 以上 | `1` | 一次能做的份数上限（原版的 stockable）。 |
| `DoNotRot` | `true`、`false` | `false` | 不会腐坏。 |
| `IsWater` | `true`、`false` | `false` | 饮品。加载器按原版处理：`CostReduceRatio` 乘 1.35，图标换成饮品图标，可以在战斗中喝。 |
| `EdibleInBattle` | `true`、`false` | `false` | 可以在战斗中使用。 |
| `Title` | 文字或 `&&key` | 无 | 配方名，见下文"文字"。 |
| `Description` | 文字或 `&&key` | 无 | 配方说明。 |

子元素：

- `<Result Item="物品" Count="2" />`：只有 `Kind="Alchemy"` 能写，且必须写。做出的物品和份数（`Count` 默认 1，1 以上）。物品的写法同 `<Ingredient>` 的 `Item`：原版写原版 key，模组物品写 Id。
- `<Ingredient>`：普通材料，每样都要。
- `<Choice>`：任选一组，里面是若干个 `<Ingredient>`，每组里有一样就够。

不管写在什么位置，加载时普通材料都排在所有 `<Choice>` 之前，和原版的读法一致。

### Ingredient

每个 `<Ingredient>` 必须且只能写下面四个属性中的一个，表示它指向什么：

| 属性 | 指向 | 例子 |
|---|---|---|
| `Item` | 具体物品。原版物品写原版 key；模组物品写它在 `.citem` 里的 Id（如 `mymod.berry`），不写原版 key | `Item="mtr_wheat"`，或 `Item="mymod.berry"` |
| `Category` | 食材类别（原版 `RPI_CATEG`），用 `\|` 连几个，满足其一即可 | `Category="VEGI\|FRUIT"` |
| `ItemCategory` | 物品分类（原版 `NelItem.CATEG`），用 `\|` 连几个，要全部满足 | `ItemCategory="TOOL\|FOOD"` |
| `Recipe` | 另一条配方做出的东西，见下文 | `Recipe="pie"` |

其它属性：

| 属性 | 取值 | 默认 | 说明 |
|---|---|---|---|
| `Need` | 整数，0 以上 | `1` | 必须放几个。 |
| `Extra` | 整数，0 以上 | `0` | 最多还能多放几个。`Need` 和 `Extra` 不能同时为 0。 |
| `NoOverfillPenalty` | `true`、`false` | `false` | 多放不降低效果（原版余剩数写成 `+n`）。 |
| `Influence` | 数，0 以上 | `1` | 影响度，百分数，和原版数据一样写（`100` 是满效果，`60` 是六成）；原版料理材料行都写了这一项，炼金材料行都不写（用默认值）。 |
| `Grade` | 0 到 4 | `0` | 材料至少要几级。 |
| `NameRule` | 整数，-1 以上 | 自动（原版 -2） | 菜名的命名规则号。`-1` 表示不参与命名，0 起是指定的组。 |

类别名（原版 `RPI_CATEG`）：`WHEAT VEGI MEAT FISH FRUIT MUSH EGG WATER FROMNOEL FLOWER SEASONING HERB OTHER CRAFTMATERIAL JEWEL ENEMY CUSHION BEAN MILK`。

分类名（原版 `NelItem.CATEG`）：`INDIVIDUAL_GRADE CURE_HP CURE_MP CURE_EP MTR FOR_FISHING WATER CURE_MP_CRACK SER_APPLY SER_CURE FRUIT FOOD DUST ANC TOOL SPECIAL SPECIAL_USE ENHANCER BOMB BOTTLE`。

写错的类别名、物品 key 不存在、配方不存在，都会让那条配方装不进去，见下文"安装失败"。

### 最小完整例子

```xml
<?xml version="1.0" encoding="utf-8"?>
<CraftTable Format="1">
  <Recipe Id="apple_pie" Kind="Cook" Unlock="Start" Title="Apple pie" Description="A pie made of apples.">
    <Ingredient Category="WHEAT" Need="2" />
    <Ingredient Item="mtr_lettuce" Need="3" Extra="2" />
    <Choice>
      <Ingredient Category="SEASONING" />
      <Ingredient Item="mtr_jelly0" />
    </Choice>
  </Recipe>
  <Recipe Id="healing_potion" Kind="Alchemy" Unlock="Book" BookPrice="300">
    <Result Item="mymod.potion" Count="2" />
    <Ingredient Item="mtr_water0" Need="2" />
    <Ingredient ItemCategory="CURE_HP" />
  </Recipe>
</CraftTable>
```

### 四类台子

| Kind | 台子 | 做出的东西 | `Result` | `Title` |
|---|---|---|---|---|
| `Cook` | 料理 | 一道菜，名字和效果由材料决定 | 不能写 | 建议写，没写时游戏显示文本 key |
| `Alchemy` | 炼金釜 | 固定的物品 | 必须写 | 不用，显示产出物品的名字 |
| `Aroma` | 香氛 | 香氛，名字由材料决定 | 不能写 | 建议写 |
| `Actihol` | Actihol 饮品 | 饮品，名字由材料决定 | 不能写 | 建议写 |

## 运行时 key

配方在游戏里的 key 由模组 Id 和配方 Id 拼成（`CctDocument.RuntimeKey`）：

1. 模组 Id 里 `A-Z a-z 0-9 _` 以外的字符换成 `_`；
2. 接上 `__`；
3. 接上配方 Id。

例：模组 Id `my.mod-x`、配方 Id `pie`，key 是 `my_mod_x__pie`。

装进原版后，配方书物品的 key 是 `Recipe_` 接上这个 key。同一个 key 已被原版或其它模组占用时，后装的那条失败。

`Recipe` 类型的材料先按本模组的配方 Id 找，找不到再把原文当作 key 去找原版或别的模组的配方。

## 学会

原版的"学会"就是贵重品栏里有这条配方的配方书。`Unlock` 决定怎么放进去：

- `Start`：每次进世界（新游戏或读档）时，贵重品栏里没有这本书就放一本。不弹获得提示。
- `Book`：不自动给。用 `CL_RECIPE_UNLOCK` 命令或 `CLAPI.Crafting.Unlock` 给出配方书，宝箱、商店等由模组自己安排。

配方书一直留在贵重品栏里，和原版的配方书一样存档。

## 文字

`Title` 和 `Description` 是显示用字符串，写法和 `.citem` 的名字一样：

- 直接写文字：`Title="Apple pie"`；
- 写 `&&key` 引用文案表：`Title="&&my_pie_name"`，`key` 查原版文本表，再查 CradleLoader 的文案表（`.clang`）。`&&key` 之外的文字原样显示。

游戏显示的文字分别来自原版的 `Recipe_title_<key>` 和 `Recipe_desc_<key>`，加载器把 `Title` 和 `Description` 登记到这两个 key 上，所以原版的配方书和配方界面照常使用它们。

## 安装失败

以下情况，那条配方不装进游戏，其它配方照常装：

- 文件格式错误，或某条配方的校验出错（没有 Id、Id 重复、类别名拼错、`Grade` 超出 0 到 4、`Need` 和 `Extra` 都是 0、Alchemy 没有 `Result`、非 Alchemy 写了 `Result`、自己引用自己等）；
- 材料指向的物品、配方不存在，或类别名加载时认不出；
- 配方 key 或配方书物品 key 已被占用。

`Title` 或 `Description` 缺失、单项的 `<Choice>` 只是提示，不影响安装。

安装失败的配方写进日志，并列在游戏的错误告知页上，内容包括模组、表的类名、配方 Id 和原因。调试控制台的 Crafting 页也能看到每条配方的安装结果。

如果一条配方的材料指向另一条配方，而那条配方装失败了，这一条也装不进去。

## C# API

`CLAPI.Crafting` 是入口，类型是 `CradleLoader.Crafting.CraftingAPI`：

| 成员 | 说明 |
|---|---|
| `string KeyOf(string modId, string recipeId)` | 模组配方 Id 对应的游戏内 key。 |
| `bool IsInstalled(string recipeKey)` | 这个 key 的配方是否已装进配方表，原版配方也算。 |
| `bool IsUnlocked(string recipeKey)` | 贵重品栏里有没有它的配方书，即是否学会。世界没开始时为 `false`。 |
| `bool Unlock(string recipeKey)` | 放一本配方书进贵重品栏。已学会、配方不存在、世界没开始时返回 `false`。 |

```csharp
string key = CLAPI.Crafting.KeyOf("my.mod-x", "pie");
if (CLAPI.Crafting.IsInstalled(key) && !CLAPI.Crafting.IsUnlocked(key))
{
    CLAPI.Crafting.Unlock(key);
}
```

## 事件命令

`CL_RECIPE_UNLOCK <配方 key>` 让玩家学会一条配方，和 `CLAPI.Crafting.Unlock` 相同：

```
CL_RECIPE_UNLOCK my_mod__apple_pie
```

配方不存在时写一条警告到事件日志。

## 调试页

调试控制台的 Crafting 页列出每个模组的每条配方：Id、运行时 key、种类、学会方式、安装结果（或失败原因）、当前是否已学会。表本身读不出来的错误也列在页首。
