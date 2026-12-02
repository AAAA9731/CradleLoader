# TODO

## CradleLoader.Map：重建相机合成 shader bundle

`CradleLoader.Map/Resources/polarismap_shaders.bundle` 仍是改名前构建的产物，内部资产路径和 shader 名还是 Polaris 命名，所以这几处暂时保留旧名：

- `CradleLoader.Map/Shaders/PolarisMapNoCameraFade.shader`（`Shader "Polaris/Map/ImageWithLightNoCameraFade"`）
- `CradleLoader.Map/Internal/CameraCompositeShaderLoader.cs`：`BundleResourceName`、`ShaderAssetName`
- `CradleLoader.Map/tools/ShaderBundleBuilder/Assets/Editor/CLMapShaderBundleBuilder.cs`
- `CradleLoader.Map/CradleLoader.Map.csproj` 里的 `EmbeddedResource`

步骤：

1. 把上面几处统一改成 CL 命名，例如 `CLMapNoCameraFade.shader`、`CL/Map/ImageWithLightNoCameraFade`、`clmap_shaders.bundle`。
2. 用本机 Unity 2022.3.62f2 打开 `CradleLoader.Map/tools/ShaderBundleBuilder`（`ProjectVersion.txt` 写的是 62f3，同一小版本，打开时确认降级即可），执行 `CLMapShaderBundleBuilder.Build`，也可以用 batchmode：`-batchmode -quit -projectPath <ShaderBundleBuilder> -executeMethod CLMapShaderBundleBuilder.Build`。
3. 确认新的 bundle 已拷到 `CradleLoader.Map/Resources/`，删除旧的 `polarismap_shaders.bundle`。
4. 进游戏后按 F11 打开地图调试页，切换 “Remove main_rendered camera shadow” 验证。
