# CradleLoader 游戏内测试

`cltest.main` 是一个 .cmod 模组包，装进游戏后跑 `Src\` 里的测试，结果写进 `BepInEx\CLTest-report.txt`。

这里只放当前要验证的测试：要测什么，就为它单独写一个测试文件，测完把文件移走，不攒成一整套每次都跑的测试。平时 `Src\` 里只有测试框架：`Framework.cs`（`[Test]`、`Check`、`Wait`、运行器）和 `TestMod.cs`（入口、面板、报告）。

## 写测试

在 `Src\` 里新建一个文件，给静态方法标 `[Test(Stage.Startup 或 Stage.World, "名字")]`。Startup 在标题画面跑；World 等玩家读档或开始新游戏后跑，没有 World 测试时 Startup 跑完就结束。

方法可以返回 `void`，也可以返回 `IEnumerator` 跨帧等待（`yield return null` 等一个游戏帧，`yield return Wait.Until(...)` 等条件）。帧都是游戏的逻辑帧（`IN.totalframe`）：开了垂直同步时它比渲染帧少，`Wait.Frames`、`Wait.Until` 和 `TimeoutFrames` 都按它数。用 `Check.*` 断言，用 `Check.Skip` 跳过；改动了游戏状态的，在 `finally` 里还原。需要玩家操作时给 `TestMod.Hint` 赋值，面板上会显示。

测试能访问 CradleLoader 的 internal 成员（项目里用 Publicizer 公开了 CradleLoader）。

## 部署

```
.\deploy.ps1                                   # 先部署 CradleLoader 本体
dotnet build tests\InGameTests -t:DeployTests  # 再放测试包
```

`DeployTests` 把 `CLTest.Main.cmod` 复制到游戏的 `Mods\`，预加载器在下次启动时装好。

## 运行

1. 启动游戏，左上角出现测试面板，标题画面先跑 Startup 阶段。
2. 有 World 阶段的测试时，按面板提示读档或开始新游戏。
3. 面板显示"全部完成"即结束。结果同时写进 `BepInEx\LogOutput.log`（以 `[CLTest]` 开头）。

## 清理

```
dotnet build tests\InGameTests -t:RemoveTests
```

删掉 `Mods\` 里的 `CLTest.Main.cmod`；预加载器下次启动时会清掉它装好的文件。测试改过设置的话，`BepInEx\config\CradleLoader\cltest.cfg` 要手动删。
