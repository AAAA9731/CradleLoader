# 自定义地图（Map）

模组可以做自己的地图：在 CradleToolkit 的 CMap Editor 里用游戏原版的图块画 `.cmap`，地图之间用 `.cmapc` 连起来，还可以挂 C# 事件、自定义原件，或者替换原版地图。CradleLoader 运行时把 `.cmap` 编译成游戏的 TMAP 文件，交给游戏加载。

## .cmap 文件

`.cmap` 是 XML，根元素是 `<cmap>`。它包含地图 key、尺寸、背景色、若干图层，以及可选的 `<script>`（地图脚本，见 [Scripts.md](Scripts.md)）。

| 属性 | 含义 |
| --- | --- |
| `version` | 必须是 `1` |
| `key` | 地图 key，必填，见"地图 key"一节 |
| `width`、`height` | 宽高，单位是格（1 格 28 像素），默认 32 和 18，取值 1 到 2340 |
| `background` | 背景色，`#RRGGBB` 或 `#RRGGBBAA`，默认 `#F5FFEE` |
| `comment` | 地图注释。游戏把它当作这张图的 Meta |

图层是 `<layer>`，`name` 必填。`key="true"` 的那一层是主层，每张图必须且只能有一个。元素写在图层里：

| 元素 | 必填属性 | 说明 |
| --- | --- | --- |
| `chip` | `image`、`x`、`y` | 图块。`image` 是 `目录/文件.png#芯片编号`，如 `forest_p/block_b_0.png#471`，`#` 后是游戏里的芯片编号。`x`、`y` 是格坐标 |
| `picture` | `image`、`x`、`y` | 装饰图。`x`、`y` 是图片中心的格坐标。`image` 写原版图片，或写 `res:路径` 用模组自己的图（见"模组图片"一节） |
| `labelPoint` | `key`、`x`、`y`、`width`、`height` | 标记点，是一个矩形（格）。`key` 决定它的用途，见各主题页 |
| `gradation`、`subMap`、`joint` | | 渐变、子地图和线。只在编辑器里画，这里不展开，细节见 `CmapDocument.cs` |

chip 和 picture 还可以写 `rotation`、`flip`、`opacity`（0 到 100，默认 100）和 `id`（同一张图里唯一）。`rotation` 对图块是 90° 的次数（对 4 取余），对图片是度数。

labelPoint 的 `focusX`、`focusY` 是焦点，单位是格，从矩形左上角算起：`0` 是第一格的中心，`-1` 是矩形中心，省略时为 `-1`。出生位置和相机对准都用焦点。

`<cmap>` 下还有 `csp`、`meshRects`、`editorAdditional`，是 TMAP 头部的附加数据，这里不展开。取值检查在 `CmapDocument.Validate` 里做，`CmapDocument.Parse` 遇到不合法的文件会抛 `CmapFormatException`。

### 最小例子

```xml
<?xml version="1.0" encoding="utf-8"?>
<cmap version="1" key="mymod_room" width="8" height="8">
  <layers>
    <layer name="main" key="true">
      <labelPoint key="start" x="2" y="6" width="1" height="1" focusX="0" focusY="0" />
      <labelPoint key="ExitD_front" x="6" y="6" width="1" height="1" focusX="0" focusY="0" />
      <chip image="forest_p/block_b_0.png#471" x="0" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="1" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="2" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="3" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="4" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="5" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="6" y="7" />
      <chip image="forest_p/block_b_0.png#471" x="7" y="7" />
    </layer>
  </layers>
</cmap>
```

`start` 是玩家进图时的出生标记点，游戏用它定位玩家。`ExitD_front` 是门，它的去向写在 `.cmapc` 里（见 [Connections.md](Connections.md)）。

### 用 CMap Editor 编辑

平时用 CradleToolkit 的 **CMap Editor** 编辑 `.cmap`，窗口标题带 `[CMap Editor]`。

- 第一次打开时，如果原版图块还没提取，顶部会提示 *Original map chips are not extracted yet*，点 **Extract** 由 `MapAssetExtractor` 从游戏里提取。提取结果按游戏目录缓存。
- **Chips** 页列出原版图块，可按名字或路径搜索。**Elements** 页列出游戏原件和本项目编译出的 `[CLMapElement]`，后者要先编译项目。
- 画笔用 B，矩形 U，擦除 E，取色 I，标记点 L，选择 V；R 旋转，F 翻转。
- **File** 菜单：`New from vanilla map...` 以原版地图为起点，`Map script...` 编辑 `<script>`，`Save`（Ctrl+S）保存。
- 图层面板的右键菜单里有 `Set as key layer`，用来设置主层。

保存后，`CradleCmapGenerator` 把 `.cmap` 打包成 `X.cmap.g.cs`，见下一节。

### 模组图片

picture 的 `image` 可以写 `res:` 加路径，用模组包 `Res/` 里的图片，路径从 `Res/` 算起，用 `/` 分隔：

```xml
<picture image="res:MapImages/sign.png" x="9" y="8" />
```

- 只能用在 picture 上。chip 写 `res:` 时整个文件不合法（`CmapFormatException`）。
- 支持 png、jpg、jpeg，每边不超过 2048 像素。路径不能有 `..`、`:`、`#`。图片按原尺寸显示，28 像素一格，和原版图片一样。
- 装图时（`[CLCmap]`、`.cmapc`、`Replace.Map`、`LoadAndEnterCmap`）读图，在游戏里登记成图片目录 `cl_img_<编号>`。编号从 65536 起，按"程序集名:路径"记在 `BepInEx\CradleLoader\map-images.txt`，以后的会话沿用，所以存档在这种图里、下次直接读档也能显示。不要手改或删除这个文件。
- 找不到、读不出或超过 2048 的图：跳过这一张 picture，日志记一条（同一张图每次运行只记一次），地图照常加载。
- 同一个世界里改了图片文件，要重新读档才能看到新图：图已经画进游戏的图集。

在 CMap Editor 里：

- **Chips** 页最上面一行是 **Mod images (Res folder)**，列出所在项目 `Res\` 下的图片（`.cmap` 要在模组项目里，往上能找到 `.csproj`）。
- **Import image...** 把选中的图片复制到 `Res\MapImages\`：内容相同就用已有的文件，同名不同内容时加 `_2`、`_3`。导入后它就是当前画笔。
- 用画笔点一下放一张 picture，图片左上角对齐点的那一格。R 转 90°，放好后可以在右侧把 Rotation 改成任意角度。矩形工具不能用模组图片。
- 缩略图和画布显示要用到提取好的原版图块（顶部的 Extract）。

## 在模组里用

```csharp
using CradleLoader.Map;

// CradleCmapGenerator 从 MyRoom.cmap 生成的类，不要手改：
[CLCmap]
internal static class MyRoom
{
    public static string Xml => ...;                             // .cmap 的 XML
    public static MapTransition Enter(Type pluginType) => ...;   // 编译、写入并进入
}

// 进入这张图：
MapTransition transition = MyRoom.Enter(typeof(ModEntry));
```

`[CLCmap]` 让启动时的扫描登记这张图。`Enter` 的 `pluginType` 传模组程序集里的任意类型，比如项目模板的入口类 `ModEntry`，用来确认所有权。不要写 `typeof(Plugin)`：文件里引用了 `CradleLoader` 命名空间时，它指的是加载器自己的类，进图时会报这张图归别人。手写 XML 也可以直接调用 `MapAPI.LoadAndEnterCmap(string xml, Type ownerType, string sourceName = ".cmap")`，或传入 `CmapDocument` 的重载。

`MapTransition` 是换图的句柄：`Status`（`Pending`、`Completed`、`Failed`）、`Error`、`IsFinished`、`TargetKey`、`FilePath`。`Finished` 在成功或失败时于主线程触发一次。

当前地图用 `MapAPI.Current`，返回 `LiveMap`。标题画面、读档中或还没进游戏时为 `null`。`LiveMap` 切图后失效，之后调用 `GetElements`、`AddChip` 等会抛 `InvalidLiveMapException`。

```csharp
LiveMap map = MapAPI.Current;
if (map != null) map.AddChip("main", "forest_p/block_b_0.png#471", 3, 7);
```

### 进入时发生什么

`LoadAndEnterCmap` 依次做：

1. 确认已经进入游戏世界（否则抛 `InvalidOperationException`），并且这个 key 没有被别的程序集登记或拥有。
2. 编译 `.cmap`，写入游戏的 `StreamingAssets/m2d/<key>.tmap`；`<script>` 非空时写入 `<key>.cmd`。
3. key 不在游戏的地图列表 `__m2d_list.dat` 里时追加进去，然后重建这张图在游戏里的地图对象。之后读到的是新文件。
4. 交给游戏的异步换图流程。加载期间画面由原版的换图遮罩盖住。进入后玩家被放到 `start` 标记点，没有时放在图的中央。

`.cmapc` 连接的地图在世界加载时做第 2、3 步，只装不进（第 1 步的程序集检查不需要：这些图本来就属于登记它们的模组）。见 [Connections.md](Connections.md)。

### 写出的文件

- `<key>.tmap` 和 `<key>.tmap.cl-map`：地图本体和所有权标记。标记里记着 `CradleLoader.Map owned TMAP v1`、key 和最后写入内容的 SHA-256；
  文件内容和记录的对不上（被别的东西改过，比如游戏更新带来了同名地图）时，就不再当成 CradleLoader 的文件，不覆盖也不删。
- `<key>.cmd` 和 `<key>.cmd.cl-map`：地图脚本和它的标记。
- `__m2d_list.dat`：只追加 key。

同名文件的标记不符时，CradleLoader 抛 `IOException`，不覆盖。脚本变空时，只删除自己写过的 `.cmd`。

`MapAPI.CreateAndEnter(MapDraft)` 也走换图，但不写标记；key 已在列表里或已有 `.tmap` 时拒绝。

## 地图 key

- 只用 ASCII 字母、数字、`_`、`-`、`.`，首字符不能是 `.`，UTF-8 不超过 255 字节。
- 不能和原版地图重名。原版的同名 `.tmap` 或 `.csv` 会让写入抛 `IOException`。要改原版地图，用 `MapAPI.Replace.Map`（见 [Replace.md](Replace.md)）。
- 进图时游戏还会用 `m2d/___whole_map_list.dat` 给地图找所属的大地图。`%HEADER` 是 `^_*` 加名字的前缀匹配，`%REG` 是不锚定的正则。地图的 key 命中某条规则，又没有对应的大地图区域（`WMItem`），而且注释里没有 `wholemap_pos`，游戏就记一条 `wholemap_pos` 错误（`WholeMapItem.initS`）。
- 避开的办法：key 用模组前缀（如 `mymod_room`），并且不以原版 `%HEADER` 的名字开头。`%REG` 规则要对着游戏里的 `___whole_map_list.dat` 核对，这个文件不在仓库里。
- 避不开时，在 `.cmap` 的 `comment` 里写一行 `wholemap_pos 大地图key..标记点`，指向大地图上已有的图标位置。找不到这个位置仍会报错（`getSpecialPosition`）。

## 调试

打开模组控制台（见 [DevConsole](../DevConsole/README.md)），Debug 窗口的 **Map** 页有两个标签。

- **Map Export**：把当前地图导出成 PNG，默认路径是游戏目录下的 `CLCaptures/<地图 key>.png`。可以选带上玩家、NPC 和敌人，扩大边界，逐层开关。
- **CMap Debug**：
  - 已登记的 `.cmap`：是否当前图、是否在加载中。可以 Reload and enter，或复制 XML。
  - Connections：登记的图、本世界是否已安装、有向路线，以及被跳过的 link 和原因。
  - Replacements：每条替换规则的 key、所有者、优先级、状态（Active、Shadowed、Disposed）、是否替换脚本、最近的错误。
  - Custom elements：已登记的原件种类，和当前图上的原件。
  - C# map events：每条绑定的触发方式、标记点、所有者、命中次数和最近的错误。

## 限制

- 宽高 1 到 2340 格。key、图层名、标记点 key 最多 255 字节（UTF-8），注释和标记点命令最多 65535 字节。
- 每张图恰好一个主层。chip 和 picture 的 `image` 不能为空。带 `flip` 的图块不能 `opacity="0"`。
- 一张图用到的图片目录最多 255 个。每张模组图片单独占一个目录，原版的每个目录也算一个。
- `LoadAndEnterCmap` 和 `Replace.Map` 只能在主线程调用，`LoadAndEnterCmap` 还要求已进入游戏世界。同一个 key 正在加载时再次调用会抛异常。
- 连接图和 `[CLCmap]` 的登记只在启动时扫描一次。改了要重启游戏。
- CradleLoader 写下的 `.tmap` 和 `.cmd` 留在游戏目录里，只在脚本变空时删除自己写过的 `.cmd`。

## 其它主题

- [Connections.md](Connections.md)：`.cmapc` 连接图，边缘出口和门的规则。
- [Scripts.md](Scripts.md)：C# 地图事件（`[CLMapEvent]`、`MapAPI.Scripts.On`）和 `.cmd` 写法。事件命令本身见 [doc/Event/README.md](../Event/README.md)。
- [Elements.md](Elements.md)：自定义地图原件（`[CLMapElement]`）。
- [Replace.md](Replace.md)：用 `.cmap` 替换原版或自定义地图（`MapAPI.Replace.Map`）。
