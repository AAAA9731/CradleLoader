# 用 .cmap 替换地图

`MapAPI.Replace.Map` 用一张 `.cmap` 替换游戏里的地图。替换发生在游戏读取地图本体的时候，不改游戏文件。被替换的可以是原版地图，也可以是 `[CLCmap]` 登记的自定义地图。

## 用法

```csharp
using CradleLoader.Map;

// 登记：key 是要替换的地图 key，cmapXml 是 .cmap 的 XML 文本
MapReplacement handle = MapAPI.Replace.Map("house_noelroom", MyHouse.Xml);

// 卸载时释放
handle.Dispose();
```

同名的重载还有 `Map(string key, CmapDocument document, int priority = 0)`，接收已解析的文档。

- 所有者取调用方的程序集，`handle.Owner` 和调试页里显示的都是它。
- 文档在登记时复制一份，之后改动原对象不影响规则。
- 文档的 `Key` 与参数 `key` 不同时，以参数为准，文档里的 key 被忽略并记一条 Info 日志。
- 文档不合法（XML 解析失败或 `Validate` 不通过）时立即抛出 `CmapFormatException`，不登记。
- 登记和释放都必须在游戏主线程上调用。

`MapAPI.Replace.Rules` 返回全部登记过的规则，按登记顺序，包括被压住的和已释放的。

## 优先级

同一个 key 可以有多条规则。生效的是未释放的规则里 `priority` 最大的；`priority` 相同时后登记的生效。被压住的规则保留，取消胜出者后它会自动生效。

同一个 key 同时有多条有效规则时，每次规则变化都记一条 Warning，列出各所有者和胜出者。

## 脚本

`.cmap` 的 `Script` 非空时，这份规则同时替换地图脚本（原版的 `m2d/<key>.cmd`）。`handle.ReplacesScript` 表示是否如此。

- 胜出规则带脚本：地图进入时读到的是规则的脚本，`@名字` 内联也取它。
- 胜出规则不带脚本：脚本仍读原版 `.cmd`。原版地图的标记点绑定通常还在，从原版地图改出来的图可以沿用这些标记点。

## 生效时机

- 在世界加载前登记（比如插件启动时），进入第一张图时替换就已经生效。
- 世界已加载时登记或释放：这张图这次还没读过本体的，第一次进图时就读到新内容；已经读过的，要到下次进世界（读档，或回标题再进）才生效，日志里记一条 Info。
  原因：地图本体每个世界只读一次，原版大地图又缓存了相邻各图的地图对象，世界里不能换掉它。
- 脚本每次进图都会重新读取，不受上面的限制。

## 失败

编译或写出地图本体失败时，错误记在 `handle.LastError` 里，并按原版读取这张图。调试窗口的 CMap Debug 页的 Replacements 块列出每条规则的 key、所有者、优先级、状态（Active、Shadowed、Disposed）、是否带脚本和最近的错误。
