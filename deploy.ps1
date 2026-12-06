<#
.SYNOPSIS
    构建并部署（或打包）CradleLoader。

.DESCRIPTION
    部署布局：
      BepInEx\plugins\CradleLoader\CradleLoader.dll            加载器本体（唯一的 BepInEx 插件）
      BepInEx\plugins\CradleLoader\libs\                        第三方运行时依赖（NVorbis 等）
      BepInEx\plugins\CradleLoader\cl_icon.png                  标题画面用的图标
      BepInEx\patchers\CradleLoader\CradleLoader.Preloader.dll  预加载器：BepInEx 扫描插件之前整理 Mods\ 里的模组包
    libs\ 归 CradleLoader 所有，每次部署先清空再放；构建前也先清空输出目录，去掉的依赖不会被带进 libs\ 或发布包。
    发布包（-Package）里是 plugins\ 和 patchers\ 两个目录，解压到游戏的 BepInEx\ 下。

    游戏目录默认读仓库根目录的 aic_path.txt（与构建用的是同一份）；-AicPath 临时覆盖，用于部署到另一份游戏安装。

.EXAMPLE
    .\deploy.ps1
    .\deploy.ps1 -Configuration Release
    .\deploy.ps1 -Package
    .\deploy.ps1 -AicPath 'D:\Games\AliceInCradle'
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string] $AicPath,
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Debug',
    [switch] $Package
)

$ErrorActionPreference = 'Stop'
if ($Package) { $Configuration = 'Release' }

$RepoRoot = $PSScriptRoot
$ProjectDir = Join-Path $RepoRoot 'CradleLoader'
$Project = Join-Path $ProjectDir 'CradleLoader.csproj'
$PreloaderDir = Join-Path $RepoRoot 'CradleLoader.Preloader'
$PreloaderProject = Join-Path $PreloaderDir 'CradleLoader.Preloader.csproj'
$Icon = Join-Path $ProjectDir 'cl_icon.png'

function Write-Step([string] $Text) { Write-Host "=== $Text ===" -ForegroundColor Cyan }

# 把构建产物放进 $Destination：CradleLoader 本体在根，其余 DLL 进 libs\（先清空）。
function Copy-Build([string] $OutputDir, [string] $Destination, [switch] $IncludeSymbols) {
    $libs = Join-Path $Destination 'libs'
    if (Test-Path -LiteralPath $libs) { Remove-Item -LiteralPath $libs -Recurse -Force }
    New-Item -ItemType Directory -Path $libs -Force | Out-Null

    Copy-Item -LiteralPath (Join-Path $OutputDir 'CradleLoader.dll') -Destination $Destination -Force
    $pdb = Join-Path $OutputDir 'CradleLoader.pdb'
    if ($IncludeSymbols -and (Test-Path -LiteralPath $pdb)) { Copy-Item -LiteralPath $pdb -Destination $Destination -Force }

    Get-ChildItem -LiteralPath $OutputDir -File -Filter '*.dll' |
        Where-Object { $_.BaseName -ne 'CradleLoader' } |
        Copy-Item -Destination $libs -Force

    Copy-Item -LiteralPath $Icon -Destination $Destination -Force
}

# 把预加载器放进 $Destination（BepInEx\patchers\CradleLoader\）。
function Copy-Preloader([string] $OutputDir, [string] $Destination, [switch] $IncludeSymbols) {
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $OutputDir 'CradleLoader.Preloader.dll') -Destination $Destination -Force
    $pdb = Join-Path $OutputDir 'CradleLoader.Preloader.pdb'
    if ($IncludeSymbols -and (Test-Path -LiteralPath $pdb)) { Copy-Item -LiteralPath $pdb -Destination $Destination -Force }
}

try {
    if (-not $AicPath) {
        $aicPathFile = Join-Path $RepoRoot 'aic_path.txt'
        if (-not (Test-Path -LiteralPath $aicPathFile -PathType Leaf)) {
            throw "aic_path.txt not found: $aicPathFile. It must hold one line: the AliceInCradle directory that contains AliceInCradle_Data. Or pass -AicPath."
        }
        $AicPath = (Get-Content -LiteralPath $aicPathFile -Raw).Trim().Trim('"')
    }
    $AicPath = (Resolve-Path -LiteralPath $AicPath).Path
    $PluginsDir = Join-Path $AicPath 'BepInEx\plugins'
    $PatchersDir = Join-Path $AicPath 'BepInEx\patchers'
    if (-not $Package -and -not (Test-Path -LiteralPath $PluginsDir -PathType Container)) {
        throw "BepInEx plugins directory not found: $PluginsDir"
    }
    # 游戏开着时 DLL 被锁，复制会只复制一半；发现就在动任何文件之前退出。只有部署才需要，打包不碰游戏目录。
    if (-not $Package -and (Get-Process -Name AliceInCradle -ErrorAction SilentlyContinue)) {
        Write-Host 'AliceInCradle is running. Close the game and run deploy.ps1 again.' -ForegroundColor Red
        exit 1
    }

    $msbuildArgs = @("-p:Configuration=$Configuration", "-p:AicGameDir=$AicPath")

    # 输出目录、游戏版本、版本号都问 MSBuild，不在脚本里重复项目文件的规则。
    $props = (& dotnet msbuild $Project -nologo -getProperty:OutDir -getProperty:AicGameVersion -getProperty:AicGameMinor -getProperty:Version @msbuildArgs | Out-String | ConvertFrom-Json).Properties
    # 只问一个属性时 MSBuild 直接输出值本身（不是 JSON）。
    $preloaderOutDir = (& dotnet msbuild $PreloaderProject -nologo -getProperty:OutDir @msbuildArgs | Out-String).Trim()
    if ($props.OutDir -notlike 'bin\*' -or $preloaderOutDir -notlike 'bin\*') {
        throw "Unexpected OutDir from MSBuild: '$($props.OutDir)', '$preloaderOutDir'."
    }
    $OutputDir = Join-Path $ProjectDir $props.OutDir
    $PreloaderOutputDir = Join-Path $PreloaderDir $preloaderOutDir

    # Copy-Build 会带走输出目录里的全部 DLL，先清空，免得上次构建留下的、已经不用的依赖混进去。
    foreach ($dir in $OutputDir, $PreloaderOutputDir) {
        if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
    }

    Write-Step "[1/2] Building CradleLoader and CradleLoader.Preloader ($Configuration)"
    & dotnet build $Project --nologo @msbuildArgs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    & dotnet build $PreloaderProject --nologo @msbuildArgs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

    if ($Package) {
        Write-Step "[2/2] Packaging (AliceInCradle $($props.AicGameVersion))"
        $dist = Join-Path $RepoRoot 'dist'
        $stage = Join-Path $dist 'stage'
        if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
        $stageRoot = Join-Path $stage 'plugins\CradleLoader'
        New-Item -ItemType Directory -Path $stageRoot -Force | Out-Null
        Copy-Build -OutputDir $OutputDir -Destination $stageRoot
        Copy-Preloader -OutputDir $PreloaderOutputDir -Destination (Join-Path $stage 'patchers\CradleLoader')
        $zip = Join-Path $dist "CradleLoader-v$($props.Version)-aic0$($props.AicGameMinor).zip"
        if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
        Compress-Archive -Path (Join-Path $stage 'plugins'), (Join-Path $stage 'patchers') -DestinationPath $zip
        Remove-Item -LiteralPath $stage -Recurse -Force
        Write-Host "Packaged: $zip" -ForegroundColor Green
    }
    else {
        Write-Step "[2/2] Deploying (AliceInCradle $($props.AicGameVersion))"
        $target = Join-Path $PluginsDir 'CradleLoader'
        New-Item -ItemType Directory -Path $target -Force | Out-Null
        Copy-Build -OutputDir $OutputDir -Destination $target -IncludeSymbols
        $preloaderTarget = Join-Path $PatchersDir 'CradleLoader'
        Copy-Preloader -OutputDir $PreloaderOutputDir -Destination $preloaderTarget -IncludeSymbols
        Write-Host "Deployed: $target" -ForegroundColor Green
        Write-Host "Deployed: $preloaderTarget" -ForegroundColor Green
    }
    exit 0
}
catch {
    Write-Host "Failed: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
