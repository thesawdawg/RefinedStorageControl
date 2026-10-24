<#
.SYNOPSIS
Build, test and create a version-labelled ZIP for manual Nexus Mods upload.
.EXAMPLE
pwsh ./Tools/Package.ps1 alpha-1
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    [Parameter(Mandatory, Position = 0)]
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot
$artifacts = Join-Path $projectRoot 'Artifacts'
$modFolder = Join-Path $artifacts 'RefinedStorageControl'
$zipPath = Join-Path $artifacts "RefinedStorageControl-$Version.zip"
$temporaryZip = Join-Path $artifacts ('.package-' + [Guid]::NewGuid().ToString('N') + '.zip')

# Build.ps1 stops on compilation/test failures and rejects game assemblies.
# Packaging never installs the mod or publishes anything.
& (Join-Path $PSScriptRoot 'Build.ps1')

$required = @(
    'ModInfo.xml', 'RefinedStorageControl.dll', '0Harmony.dll',
    'Harmony-LICENSE.txt', 'README.txt', 'Settings.xml',
    'Config/blocks.xml', 'Config/items.xml', 'Config/recipes.xml',
    'Config/progression.xml', 'Config/Localization.csv', 'Resources/rsc.unity3d'
)
foreach ($relative in $required) {
    if (-not (Test-Path -LiteralPath (Join-Path $modFolder $relative) -PathType Leaf)) {
        throw "Package is missing required file: $relative"
    }
}

try {
    # Include the folder itself: unzip directly into the game's Mods directory.
    Compress-Archive -LiteralPath $modFolder -DestinationPath $temporaryZip -CompressionLevel Optimal
    $archive = [IO.Compression.ZipFile]::OpenRead($temporaryZip)
    try {
        $entries = @($archive.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
        foreach ($relative in $required) {
            if ($entries -cnotcontains "RefinedStorageControl/$relative") {
                throw "ZIP verification failed: missing $relative"
            }
        }
        foreach ($entry in $entries) {
            if (-not $entry.StartsWith('RefinedStorageControl/', [StringComparison]::Ordinal)) {
                throw "ZIP verification failed: unexpected path $entry"
            }
        }
        $fileCount = @($archive.Entries | Where-Object { $_.Name.Length -gt 0 }).Count
    }
    finally {
        $archive.Dispose()
    }
    # Replace an earlier ZIP for this label only after the new one is verified.
    Move-Item -LiteralPath $temporaryZip -Destination $zipPath -Force
}
finally {
    if (Test-Path -LiteralPath $temporaryZip) {
        Remove-Item -LiteralPath $temporaryZip -Force
    }
}

Write-Output "Package: $zipPath"
Write-Output "Contents: $fileCount files under RefinedStorageControl/"
Write-Output ('SHA256: ' + (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash)
Write-Output 'Version is the archive label; ModInfo.xml and assembly versions are unchanged.'
