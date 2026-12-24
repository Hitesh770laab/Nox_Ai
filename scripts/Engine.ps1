function Read-NoxEngineManifest {
    $files = [ordered]@{}
    foreach ($line in Get-Content -LiteralPath (Join-Path $PSScriptRoot 'engine.sha256')) {
        if ($line -notmatch '^([0-9a-f]{64})  ([\w.-]+\.(dll|exe|gguf))$') {
            throw "Invalid engine manifest line: $line"
        }
        $files.Add($Matches[2], $Matches[1])
    }
    return $files
}

function Test-NoxFile {
    param([string]$Path, [string]$Expected)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return $false }
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -eq $Expected
}

function Get-NoxDownload {
    param([string]$Url, [string]$Path, [string]$Expected)
    if (Test-NoxFile $Path $Expected) { return }
    $partial = $Path + '.' + [guid]::NewGuid().ToString('N') + '.part'
    $curl = Join-Path $env:SystemRoot 'System32\curl.exe'
    if (-not (Test-Path -LiteralPath $curl)) {
        throw 'Windows curl.exe is required for the automatic engine download. Alternatively use -OfflineEngine.'
    }
    Write-Host "Downloading $Url"
    & $curl --fail --location --proto '=https' --proto-redir '=https' --retry 2 --output $partial $Url
    if ($LASTEXITCODE -ne 0) { throw "Download failed. Check your connection and retry. Partial file: $partial" }
    if (-not (Test-NoxFile $partial $Expected)) { throw "SHA-256 mismatch for $Url. The download was not installed." }
    [IO.File]::Copy($partial, $Path, $true)
    [IO.File]::Delete($partial)
}

function Install-NoxEngine {
    param([string]$Destination, [string]$OfflineEngine)
    $manifest = Read-NoxEngineManifest
    $null = [IO.Directory]::CreateDirectory($Destination)
    $runtime = $null
    try {
        foreach ($name in $manifest.Keys) {
            $target = Join-Path $Destination $name
            $hash = $manifest[$name]
            if (Test-NoxFile $target $hash) { continue }
            if ($OfflineEngine) {
                $original = Join-Path $OfflineEngine $name
                if (-not (Test-NoxFile $original $hash)) { throw "Missing or incorrect engine file: $original" }
                [IO.File]::Copy($original, $target, $true)
            } elseif ($name.EndsWith('.gguf')) {
                $revision = '91cad51170dc346986eccefdc2dd33a9da36ead9'
                Get-NoxDownload "https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/resolve/$revision/$name" $target $hash
            } else {
                if ($null -eq $runtime) {
                    $archive = 'llama-b13702-bin-win-cpu-x64.zip'
                    $zip = Join-Path (Split-Path -Parent $Destination) "..\$archive"
                    $url = "https://github.com/ggml-org/llama.cpp/releases/download/b13702/$archive"
                    Get-NoxDownload $url $zip '538614a5b60bf6d79094af45a715b248b44ea0cea9253f71d700e2d94bf820d3'
                    $runtime = [IO.Compression.ZipFile]::OpenRead($zip)
                }
                $entry = $runtime.GetEntry($name)
                if ($null -eq $entry) { throw "File missing in the Windows runtime: $name" }
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
            }
            if (-not (Test-NoxFile $target $hash)) { throw "Installed file failed verification: $name" }
        }
    } finally {
        if ($null -ne $runtime) { $runtime.Dispose() }
    }
    Write-Host "Verified $($manifest.Count) engine files."
}
