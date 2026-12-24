[CmdletBinding()]
param(
    [switch]$WithAI,
    [switch]$Interactive
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'scripts\Compile.ps1')
$testRoot = Join-Path $PSScriptRoot 'build\tests'
$null = [IO.Directory]::CreateDirectory($testRoot)
$targets = [ordered]@{
    'Check' = 'Check'
    'ToolsCheck' = 'Check'
    'gridtest' = 'GridTest'
    'orbittest' = 'OrbitTest'
}
if ($WithAI) {
    if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'build\Nox\Engine\llama-completion.exe'))) {
        throw 'Build with -WithEngine or -OfflineEngine before running the AI tests.'
    }
    $targets.Add('aitest', 'TestAI')
}
if ($Interactive) { $targets.Add('ToolsDesktopCheck','Check') }

Push-Location -LiteralPath $PSScriptRoot
try {
    foreach ($name in $targets.Keys) {
        $binary = Join-Path $testRoot "$name.exe"
        Write-Host "Running $name"
        Build-NoxTarget -Root $PSScriptRoot -Output $binary -Test "$name.cs" -EntryPoint $targets[$name]
        if ($name -eq 'ToolsDesktopCheck') {
            & $binary (Join-Path $testRoot 'desktop.log')
        } else {
            & $binary
        }
        if ($LASTEXITCODE -ne 0) { throw "$name failed with exit code $LASTEXITCODE." }
    }
    if ($WithAI) {
        & (Join-Path $testRoot 'Check.exe') flow
        if ($LASTEXITCODE -ne 0) { throw 'Offline chat integration test failed.' }
    }
} finally {
    Pop-Location
}
Write-Host 'All requested checks passed.'
