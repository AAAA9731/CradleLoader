# Content

各模块共用的内容注册工具，命名空间 `CradleLoader.Content`：按特性扫描注册类，按键注册内容并处理重复键。
本地化（`.clang`）、AI（`.cai`、`.cnpc`）、Addons（物品、插件、技能）都用它。
这两个类型是加载器内部的（`internal`），模组不能直接调用；这一页写给维护加载器的人看。

## 扫描注册类：`ContentRegistrarScanner`

```csharp
int count = ContentRegistrarScanner.ScanAndRun<MyAutoRegistrationAttribute, IMyRegistrar>(
    (registrar, type) => registrar.Register(/* 自己的注册协议 */));
```

在所有已加载插件的程序集里找标了 `TAttr` 的类。抽象类、接口、没实现 `TRegistrar` 的类跳过，其余逐个实例化（可以是非公开构造函数）后交给回调。
一个类出错不影响其它类；不传 `onError` 时，错误经 `CLAPI.Errors.Report` 上报。返回成功处理的个数。

## 按键注册：`ContentCatalog<TKey, TValue>`

`TryRegister(key, value, source)` 注册一条内容，`source` 标明来源（模组、文件等）。

- 同一来源再次注册同一个键：覆盖旧值，返回 `true`；传了 `onSameSourceOverwrite` 会收到一条提示。
- 不同来源注册同一个键是冲突，按构造时选的 `ContentConflictPolicy` 处理：
  - `ThrowImmediately`（默认）：抛 `InvalidOperationException`。
  - `KeepFirst`：返回 `false`，保留先注册的，调用方自己处理冲突。

其它成员：`TryGet`、`Remove`、`Snapshot`（当前内容的一份拷贝）。
