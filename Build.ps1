[CmdletBinding()]
param(
    [switch]$WithEngine,
    [switch]$Package,
    [string]$OfflineEngine
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
. (Join-Path $PSScriptRoot 'scripts\Compile.ps1')
. (Join-Path $PSScriptRoot 'scripts\Engine.ps1')

$destination = Join-Path $PSScriptRoot 'build\Nox'
$binary = Join-Path $destination 'NoxDock.exe'
$null = [IO.Directory]::CreateDirectory($destination)
Build-NoxTarget -Root $PSScriptRoot -Output $binary

$files = @('NoxDock.exe', 'Quick start.txt', 'THIRD-PARTY.md')
$licenseDir = Join-Path $PSScriptRoot 'Licenses'
foreach ($file in Get-ChildItem -LiteralPath $licenseDir -File -Recurse | Sort-Object FullName) {
    $files += $file.FullName.Substring($PSScriptRoot.Length + 1)
}
foreach ($file in $files) {
    if ($file -eq 'NoxDock.exe') { continue }
    $target = Join-Path $destination $file
    $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $target))
    [IO.File]::Copy((Join-Path $PSScriptRoot $file), $target, $true)
}

if ($WithEngine -or $OfflineEngine -or $Package) {
    if ($OfflineEngine) { $OfflineEngine = (Resolve-Path -LiteralPath $OfflineEngine).Path }
    Install-NoxEngine -Destination (Join-Path $destination 'Engine') -OfflineEngine $OfflineEngine
}
Write-Host "Built $binary"
if (-not $Package) { return }

# Package only the app, notices and checked runtime files. Development files and
# any unrelated files in a previous build directory stay out of the release.
$manifest = Read-NoxEngineManifest
foreach ($name in $manifest.Keys) { $files += "Engine\$name" }
$version = [Reflection.AssemblyName]::GetAssemblyName($binary).Version.ToString(3)
$dist = Join-Path $PSScriptRoot 'dist'
$null = [IO.Directory]::CreateDirectory($dist)
$filename = "Nox-Dock-$version-win-x64.zip"
$path = Join-Path $dist $filename
$temp = $path + '.' + [guid]::NewGuid().ToString('N') + '.part'
$archive = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in $files) {
        $entryName = 'Nox/' + $file.Replace('\','/')
        $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, (Join-Path $destination $file), $entryName, [IO.Compression.CompressionLevel]::Fastest)
    }
} finally {
    $archive.Dispose()
}
if ([IO.File]::Exists($path)) {
    [IO.File]::Replace($temp, $path, [System.Management.Automation.Language.NullString]::Value)
} else {
    [IO.File]::Move($temp, $path)
}
$hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$path.sha256", "$hash  $filename" + [Environment]::NewLine, [Text.Encoding]::ASCII)
Write-Host "Release $path"
Write-Host "SHA-256 $hash"
