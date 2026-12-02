<#
.SYNOPSIS
    构建、部署或打包 CradleLoader 与十二个普通 DLL 组件。

.DESCRIPTION
    CradleLoader.dll 是唯一带 BepInPlugin 的插件，放在 BepInEx\plugins\CradleLoader\。
    CradleLoader.UI/Res/Lang/Magic/Addons/Map/Diagnostics/Save/Event/Particles/AI 都是普通类库，
    放在 BepInEx\plugins\CradleLoader\libs\，由 CradleLoader 的组件宿主发现并驱动。

    游戏根目录（含 AliceInCradle_Data 的那一层）默认从仓库根的 aic_path.txt 读取——
    那是整套构建流程唯一的路径配置，MSBuild 侧的 Directory.Build.props 读的也是它。
    -AicPath 只是临时覆盖它，用来往另一份游戏安装上部署。该路径同时用于编译期游戏程序集
    引用；非 Package 模式下也作为部署目标。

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

if ($Package) { $Configuration = 'Release' }
$ErrorActionPreference = 'Stop'

$RepoRoot = $PSScriptRoot
$AicPathFile = Join-Path $RepoRoot 'aic_path.txt'

if (-not $AicPath) {
    if (-not (Test-Path -LiteralPath $AicPathFile -PathType Leaf)) {
        throw "aic_path.txt not found: $AicPathFile`nCreate it with a single line holding the AliceInCradle install directory (the one that contains AliceInCradle_Data), or pass -AicPath to override it."
    }
    $AicPath = (Get-Content -LiteralPath $AicPathFile -Raw).Trim().Trim('"')
    if (-not $AicPath) { throw "aic_path.txt is empty: $AicPathFile" }
}

$AicPath = (Resolve-Path -LiteralPath $AicPath -ErrorAction Stop).Path
$ManagedDir = Join-Path $AicPath 'AliceInCradle_Data\Managed'
$GameManagersFile = Join-Path $AicPath 'AliceInCradle_Data\globalgamemanagers'
$GameVersion = if (Test-Path -LiteralPath $GameManagersFile) { [regex]::Match([IO.File]::ReadAllText($GameManagersFile), '0\.\d{2}[a-z]?\d*').Value } else { '' }
if (-not $GameVersion) { throw "Could not determine the AliceInCradle version from $GameManagersFile" }
# 与 build\CradleLoader.GameVersion.props 的 OutputPath 约定一致：bin\<Configuration>\aic0<minor>\<tfm>
$GameTag = 'aic0' + $GameVersion.Substring(2, 2)
$Solution = Join-Path $RepoRoot 'CradleLoader.slnx'
$CoreProject = Join-Path $RepoRoot 'CradleLoader\CradleLoader.csproj'
$CoreAssembly = 'CradleLoader'
$Projects = @(
    @{ Name = 'CradleLoader'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.UI'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.Res'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.Lang'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.Magic'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.Addons'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.Map'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.Diagnostics'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.Save'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.Event'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.Particles'; Tfm = 'netstandard2.1' },
    @{ Name = 'CradleLoader.AI'; Tfm = 'netstandard2.1' }
)

$PluginsDir = Join-Path $AicPath 'BepInEx\plugins'
$CLDir = Join-Path $PluginsDir 'CradleLoader'
$LibsDir = Join-Path $CLDir 'libs'
$DistDir = Join-Path $RepoRoot 'dist'
$StageRoot = Join-Path $DistDir 'stage\CradleLoader'
$StageLibs = Join-Path $StageRoot 'libs'
$AssetFiles = @(@{ Source = 'CradleLoader\cl_icon.png'; Name = 'cl_icon.png' })

function Write-Step([string] $Text) { Write-Host "=== $Text ===" -ForegroundColor Cyan }

function Invoke-Build {
    & dotnet build $Solution -c $Configuration --nologo "-p:AicGameDir=$AicPath"
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $Solution" }
}

function Get-ProjectOutput([hashtable] $Project) {
    Join-Path $RepoRoot "$($Project.Name)\bin\$Configuration\$GameTag\$($Project.Tfm)"
}

function Copy-Unique([object[]] $Files, [string] $Destination) {
    if (-not (Test-Path -LiteralPath $Destination)) {
        New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    }
    $Files | Group-Object Name | ForEach-Object {
        Copy-Item -LiteralPath $_.Group[0].FullName -Destination $Destination -Force
    }
}

function Copy-Outputs([string] $Destination, [string] $LibsDestination, [switch] $IncludeSymbols) {
    $patterns = @('*.dll')
    if ($IncludeSymbols) { $patterns += '*.pdb' }
    $files = @()
    foreach ($project in $Projects) {
        $output = Get-ProjectOutput $project
        if (-not (Test-Path -LiteralPath $output)) { throw "Build output directory not found: $output" }
        $files += Get-ChildItem -Path (Join-Path $output '*') -File -Include $patterns
    }
    Copy-Unique @($files | Where-Object { $_.BaseName -eq $CoreAssembly }) $Destination
    Copy-Unique @($files | Where-Object { $_.BaseName -ne $CoreAssembly }) $LibsDestination
}

function Copy-Assets([string] $Destination) {
    foreach ($asset in $AssetFiles) {
        $source = Join-Path $RepoRoot $asset.Source
        if (-not (Test-Path -LiteralPath $source)) { throw "Bundled asset not found: $source" }
        Copy-Item -LiteralPath $source -Destination (Join-Path $Destination $asset.Name) -Force
    }
}

function Get-Version {
    ([xml](Get-Content -LiteralPath $CoreProject -Raw)).Project.PropertyGroup.Version |
        Where-Object { $_ } | Select-Object -First 1
}

try {
    if (-not (Test-Path -LiteralPath $ManagedDir -PathType Container)) {
        throw "AliceInCradle_Data\Managed was not found under AicPath: $AicPath"
    }
    if (-not $Package -and -not (Test-Path -LiteralPath $PluginsDir)) {
        throw "BepInEx plugins directory not found under AicPath: $PluginsDir"
    }
    Write-Step "[1/2] Building CradleLoader ($Configuration, AliceInCradle $GameVersion)"
    Invoke-Build
    if ($Package) {
        Write-Step '[2/2] Packaging release zip'
        # 只清理暂存目录：dist 里可能还放着其它游戏版本的发布包。
        $StageDir = Join-Path $DistDir 'stage'
        if (Test-Path -LiteralPath $StageDir) { Remove-Item -LiteralPath $StageDir -Recurse -Force }
        New-Item -ItemType Directory -Path $StageLibs -Force | Out-Null
        Copy-Outputs -Destination $StageRoot -LibsDestination $StageLibs
        Copy-Assets -Destination $StageRoot
        $version = Get-Version
        if (-not $version) { $version = 'unversioned' }
        $zipPath = Join-Path $DistDir "CradleLoader-v$version-$GameTag.zip"
        if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
        Compress-Archive -Path $StageRoot -DestinationPath $zipPath
        Remove-Item -LiteralPath (Join-Path $DistDir 'stage') -Recurse -Force
        Write-Host "Packaged: $zipPath" -ForegroundColor Green
        exit 0
    }
    Write-Step '[2/2] Deploying CradleLoader and component DLLs'
    Copy-Outputs -Destination $CLDir -LibsDestination $LibsDir -IncludeSymbols
    Copy-Assets -Destination $CLDir
    Write-Host "Deployed: $CLDir" -ForegroundColor Green
    exit 0
}
catch {
    Write-Host "Failed: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
