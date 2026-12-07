<#
.SYNOPSIS
    Builds and deploys (or packages) CradleLoader.

.DESCRIPTION
    Deploy layout:
      BepInEx\plugins\CradleLoader\CradleLoader.dll            the loader itself (the only BepInEx plugin)
      BepInEx\plugins\CradleLoader\libs\                        third-party runtime dependencies (NVorbis etc.)
      BepInEx\plugins\CradleLoader\cl_icon.png                  icon used on the title screen
      BepInEx\patchers\CradleLoader\CradleLoader.Preloader.dll  preloader: sorts out mod packages in Mods\ before BepInEx scans plugins
    libs\ belongs to CradleLoader and is emptied before every deploy; the output folder is also emptied before building, so removed dependencies never end up in libs\ or the release package.
    The release package (-Package) contains the two folders plugins\ and patchers\; extract it into the game's BepInEx\.

    The game folder is read by default from aic_path.txt at the repository root (the same file the build uses); -AicPath overrides it temporarily to deploy to another game install.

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

# Put the build output into $Destination: CradleLoader itself at the root, other DLLs into libs\ (emptied first).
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

# Put the preloader into $Destination (BepInEx\patchers\CradleLoader\).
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
    # While the game is running its DLLs are locked and a copy would only half succeed; detect that and exit before touching any file. Only deploying needs this; packaging does not touch the game folder.
    if (-not $Package -and (Get-Process -Name AliceInCradle -ErrorAction SilentlyContinue)) {
        Write-Host 'AliceInCradle is running. Close the game and run deploy.ps1 again.' -ForegroundColor Red
        exit 1
    }

    $msbuildArgs = @("-p:Configuration=$Configuration", "-p:AicGameDir=$AicPath")

    # Ask MSBuild for the output folder, game version and version number instead of repeating the project file rules in the script.
    $props = (& dotnet msbuild $Project -nologo -getProperty:OutDir -getProperty:AicGameVersion -getProperty:AicGameMinor -getProperty:Version @msbuildArgs | Out-String | ConvertFrom-Json).Properties
    # When asked for a single property, MSBuild prints the value itself (not JSON).
    $preloaderOutDir = (& dotnet msbuild $PreloaderProject -nologo -getProperty:OutDir @msbuildArgs | Out-String).Trim()
    if ($props.OutDir -notlike 'bin\*' -or $preloaderOutDir -notlike 'bin\*') {
        throw "Unexpected OutDir from MSBuild: '$($props.OutDir)', '$preloaderOutDir'."
    }
    $OutputDir = Join-Path $ProjectDir $props.OutDir
    $PreloaderOutputDir = Join-Path $PreloaderDir $preloaderOutDir

    # Copy-Build takes every DLL in the output folder, so empty it first to keep unused dependencies from earlier builds out.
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
