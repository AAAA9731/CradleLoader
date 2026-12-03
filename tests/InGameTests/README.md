# CradleLoader 游戏内自动测试

`cltest.main` 是一个 .cmod 模组包，装进游戏后自动检查 CradleLoader 的各项功能。它自己就是模组包，所以 .cmod 加载器本身也在测试范围内。

## 部署

```
.\deploy.ps1                                   # 先部署 CradleLoader 本体
dotnet build tests\InGameTests -t:DeployTests  # 再放测试包
```

`DeployTests` 把 `CLTest.Main.cmod` 和 `Fixtures\` 里的夹具包复制到游戏的 `Mods\`。夹具包是一组故意写错的包（Id 重复、缺依赖、循环依赖、版本号不对等），用来检查预加载器和加载器给出的状态和原因。CradleLoader 本体（含预加载器）要先用 deploy.ps1 部署，测试包由预加载器在下次启动时装好。

## 运行

1. 启动游戏。左上角出现测试面板，标题画面上先自动跑 Startup 阶段。
2. 读一个存档或开始新游戏，World 阶段自动开始。测试会临时改动剧情标记、金币、物品、HP/MP，每条结束都会还原；还是建议用不要紧的存档。
3. 面板提示换图时，穿过任意一扇门走到另一张地图。5 分钟内没换图，这条测试就跳过。
4. 面板显示“全部完成”即结束。

结果同时写进 `BepInEx\LogOutput.log`（以 `[CLTest]` 开头）和 `BepInEx\CLTest-report.txt`。

部分测试会故意制造错误（错误上报、处理函数异常隔离），上下文都带 `[CLTest 预期错误]`；夹具包缺依赖时 BepInEx 也会记错误。所以标题画面出现“以下模组加载失败”告知页和错误告知页、模组管理页里出现一批“未加载”的 CLTest 包，都是正常的。

## 清理

```
dotnet build tests\InGameTests -t:RemoveTests
```

只删 `Mods\` 里由测试放进去的包。设置页里的“CradleLoader 自动测试”分组对应 `BepInEx\config` 下的 `cltest.cfg`，可以一并删掉。

## 写新测试

在 `Src\` 里给静态方法标 `[Test(Stage.Startup 或 Stage.World, "名字")]`。方法可以返回 `void`，也可以返回 `IEnumerator` 跨帧等待（`yield return null` 等一帧，`yield return Wait.Until(...)` 等条件）。用 `Check.*` 断言，用 `Check.Skip` 跳过；改动了游戏状态的，在 `finally` 里还原。
