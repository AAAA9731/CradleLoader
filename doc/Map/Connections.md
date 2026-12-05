# 自定义地图的连接图（.cmapc）

模组的 `.cmap` 自定义地图可以用连接图互相连起来：玩家走出一张图的边缘或进入一扇门，落到另一张图。连接图由 CradleToolkit 生成的 `.cmapc` 描述，每个项目一份。CradleLoader 在启动时读取它。

## 登记

在 CradleToolkit 里生成的类上标特性。类是 `static` 类，有 `public static string Xml` 属性返回 XML 文本。

```csharp
using CradleLoader.Map;

[CLCmap]
internal static class forest_a
{
    public static string Xml => "...";   // .cmap 的 XML
}

[CLCmapConnections]
internal static class MapConnections   // 类名 = 文件名 + Connections（已以 Connections 结尾就不加）
{
    public static string Xml => "...";   // .cmapc 的 XML
}
```

- `[CLCmap]` 登记一张地图，地图 key 取 XML 里的 key。同一个 key 被两处登记时，先登记的生效，后面的记错误日志并跳过。
- `[CLCmapConnections]` 每个程序集只认第一份，其余记错误日志。多个程序集的连接会合并成一张图。
- 扫描只在启动时做一次。改了 `.cmapc` 或新增地图后要重启游戏。

## .cmapc 格式

```xml
<cmapc version="1">
  <link map="forest_a" lp="ExitR_east" toMap="forest_b" toLp="ExitL_west" />
  <link map="house" lp="ExitD_front" toMap="town" toLp="Entry_house" oneWay="true" />
  <editor><node map="forest_a" x="0" y="0" /></editor>
</cmapc>
```

- `link` 连接两个标记点。`oneWay="true"` 只有 `lp` → `toLp` 一个方向，默认两个方向都通。
- `editor` 里的节点位置只给编辑器用，游戏不读。

## 规则

游戏加载时对合并后的连接图做检查（`CmapcDocument.Validate`）。出错的 link 会被跳过，并写一条错误日志。调试窗口的 CMap Debug 页列出跳过的 link 和原因。

- 两端不能在同一张图上。
- 出发端必须是出口：边缘出口 `ExitL_<名>`、`ExitT_<名>`、`ExitR_<名>`、`ExitB_<名>`，或门 `ExitD_<名>`。其它标记点只能当落点，只能出现在单向连接的终点。
- 边缘出口只能落到对边的边缘出口：`ExitR_` 连 `ExitL_`，`ExitB_` 连 `ExitT_`。名字可以不同。
- 一个出发点只能有一条路线。双向 link 的两端都算出发点。
- 两端的地图必须是登记图，标记点必须在对应的 `.cmap` 里。

## 边缘出口

玩家从 `ExitR_east` 走出右边缘，落到 `forest_b` 的 `ExitL_west`，方向是向右。

运行时在世界就绪时安装连接图涉及的登记图。进图时，原版为 `ExitR_east` 找出口矩形；登记图上的出口由连接图给出，不需要在地图里另做设置。

## 门

门 `ExitD_<名>` 的目标写进门的说明：编译地图前，运行时把从这扇门出发的 link 写成说明里的 `goto <目标图>` 和 `jump_at <落点>`，原有的这两行会被替换。落点可以是目标图里的任意标记点。

## 世界安装

世界就绪（原版大地图列表填好之后，第一张图进入之前），连接图涉及的登记图都会被安装：写出 `.tmap` 和 `.cmd`，并换成新的地图对象。只安装，不进图。安装失败只记错误，不影响进入游戏。

安装和进入是分开的。`MapAPI.LoadAndEnterCmap` 会先安装再进入，安装时同样写入门的说明。

## 限制

- 只连登记图（自定义地图）。原版地图不参与连接图。
- 边缘出口的落点只带方向和目标图。原版大地图脚本里能设的 `walk_in`、`sync_pos` 等标志这里都是默认值。
- 连接图在启动时读取，改了要重启游戏。
