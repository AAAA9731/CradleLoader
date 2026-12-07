# AicTmapToCmap

将 AliceInCradle 原版 TMAP v4 转成 CradleLoader.Map 可编辑的 `.cmap`，支持单文件、目录批量和递归转换。

```powershell
# 在 CradleLoader 仓库根目录运行；<游戏目录> 是含 AliceInCradle_Data 的那一层
dotnet run --project tools\AicTmapToCmap -- `
  "<游戏目录>\AliceInCradle_Data\StreamingAssets\m2d\forest_01.tmap" `
  -o "out\forest_01.cmap"
```

若要把结果编译并进入游戏测试，可添加 `--key cl_test_forest_01`，避免与原版 key 冲突；
仅做编辑器与原版视觉对照时则可保留默认 key。

批量转换：

```powershell
dotnet run --project tools\AicTmapToCmap -- `
  "<游戏目录>\AliceInCradle_Data\StreamingAssets\m2d" `
  -o "out\cmap" --recursive
```

程序默认从当前目录（或程序所在目录）往上找 CradleLoader 仓库，用它根目录的 `aic_path.txt` 定位游戏（和 `deploy.ps1` 用的是同一个文件），并读取
`AliceInCradle_Data/StreamingAssets/m2d/__m2d_chips.dat`，以还原 TMAP 中的 imageId、
PixelLiner 源路径和图像几何。也可使用 `--game-root` 或 `--chips` 显式指定。

- 输入 TMAP 始终只读；已有输出默认拒绝覆盖，需明确添加 `--force`。
- 目录批量模式忽略 `*.old.tmap` 备份；显式传入该文件时仍会解析并报告其中的结构错误。
- 生成的 CMAP 不含原版 PNG/PXLS 像素数据，只含资源路径引用和地图结构。
- CP/PIC、PAT_CHANGE、LP、GRD（含 SLICER）、SM、JOINT、CSP、编辑器附加字段和网格矩形都会转换。
- 每个输出都会经过 CradleLoader.Map 正式 CMAP 校验器，结构错误时不写文件。
