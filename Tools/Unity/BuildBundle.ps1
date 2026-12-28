param(
    # Must match the game's Unity minor release (3.5 b16 ships 2022.3.62f2).
    [string]$UnityExe,
    [switch]$SkipBlender,
    # Comma-separated model names to render and export again; all when empty.
    [string]$Only
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot)

if (-not $UnityExe) {
    $editors = if ($IsLinux) { "$HOME/Unity/Hub/Editor/2022.3.62*/Editor/Unity" }
        else { 'C:\Program Files\Unity\Hub\Editor\2022.3.62*\Editor\Unity.exe' }
    $UnityExe = Get-ChildItem $editors -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $UnityExe -or -not (Test-Path -LiteralPath $UnityExe)) {
    throw 'Unity 2022.3.62 not found; pass -UnityExe <path to the Unity editor>.'
}
# Unity 2022 needs libxml2.so.2, which newer Linux releases no longer ship. Use
# private copies when present, for this process only (see DEVELOPMENT.md).
$compatLibs = "$HOME/Unity/compat-libs"
$useCompatLibs = $IsLinux -and (Test-Path -LiteralPath $compatLibs)

# Models first: the bundle is built from Art/Models/*.fbx.
if (-not $SkipBlender) {
    $blender = if ($IsLinux) {
        Get-Command blender -CommandType Application -ErrorAction SilentlyContinue |
            Select-Object -First 1 -ExpandProperty Source
    } else {
        Get-ChildItem 'C:\Program Files\Blender Foundation\Blender*\blender.exe' -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
    if (-not $blender) { throw 'Blender not found; run with -SkipBlender to reuse Art/Models.' }
    & $blender -b --factory-startup --python-exit-code 1 -P (Join-Path $repo 'Tools/Art/rsc_art.py') -- $repo $(if ($Only) { '--only', $Only }) | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Blender export failed.' }
}

$project = Join-Path $PSScriptRoot 'RscBundle'
$log = Join-Path $project 'Logs/bundle-build.log'
New-Item -ItemType Directory -Force -Path (Split-Path $log) | Out-Null
$savedLibraryPath = $env:LD_LIBRARY_PATH
try {
    # Set after Blender has run: only Unity should see these libraries.
    if ($useCompatLibs) { $env:LD_LIBRARY_PATH = (@($compatLibs, $savedLibraryPath) | Where-Object { $_ }) -join ':' }
    $p = Start-Process -FilePath $UnityExe -Wait -PassThru -NoNewWindow -ArgumentList @(
        '-batchmode', '-quit', '-nographics',
        '-projectPath', "`"$project`"",
        '-executeMethod', 'RscBundleBuilder.Build',
        '-rscRoot', "`"$repo`"",
        '-logFile', "`"$log`"")
} finally {
    $env:LD_LIBRARY_PATH = $savedLibraryPath
}
Select-String -LiteralPath $log -Pattern '\[RSC\]|error CS' | ForEach-Object { $_.Line }
if ($p.ExitCode -ne 0) { throw "Unity bundle build failed (exit $($p.ExitCode)); see $log" }
"Bundle: " + (Join-Path $repo 'Mod/Resources/rsc.unity3d')
