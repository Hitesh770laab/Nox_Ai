# The Windows .NET Framework C# compiler accepts C# 5.
function Build-NoxTarget {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][string]$Output,
        [string]$Test,
        [string]$EntryPoint = 'Check'
    )
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
        throw 'The Windows x64 .NET Framework compiler is required.'
    }

    $src = Join-Path $Root 'src'
    $options = @(
        '/nologo', '/platform:x64', '/langversion:5', '/optimize+', '/codepage:65001',
        "/out:$Output", "/win32icon:$src\Nox.ico", "/win32manifest:$src\Nox.manifest"
    )
    $references = @(
        'WPF\PresentationFramework', 'WPF\PresentationCore', 'WPF\WindowsBase',
        'WPF\UIAutomationClient', 'WPF\UIAutomationTypes', 'WPF\System.Speech',
        'System.Xaml', 'System.Windows.Forms', 'System.Drawing', 'System.Security',
        'System.Web.Extensions'
    )
    foreach ($name in $references) {
        $options += "/reference:$framework\$name.dll"
    }
    $files = @(Get-ChildItem -LiteralPath $src -File -Filter '*.cs' |
        Sort-Object Name | Select-Object -ExpandProperty FullName)
    if ($Test) {
        $options += '/target:exe', "/main:$EntryPoint"
        $files += Join-Path (Join-Path $Root 'tests') $Test
    } else {
        $options += '/target:winexe'
    }
    & $compiler @options @files
    if ($LASTEXITCODE -ne 0) { throw "Compilation of $Output failed." }
}
