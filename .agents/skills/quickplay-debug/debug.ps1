#requires -Version 7.0
param([switch]$ListOnly)
$ErrorActionPreference = 'Stop'
function Invoke-BuildStep {
    Write-Host ($args -join ' ')
    if ($ListOnly) { return }
    $parameters = $args[1..($args.Count - 1)]
    & $args[0] @parameters
    if ($LASTEXITCODE) { throw "Byggsteget misslyckades ($LASTEXITCODE)" }
}
Push-Location (Resolve-Path "$PSScriptRoot/../../..")
try {
    if (!$ListOnly -and !(Test-Path src/Bass/x64/bass.dll -PathType Leaf)) { throw 'Saknar src/Bass/x64/bass.dll' }
    Invoke-BuildStep dotnet build src/QuickPlay.WinUI/QuickPlay.WinUI.csproj -c Debug '-p:Platform=x64' -r win-x64
    Invoke-BuildStep dotnet run --project tests/QuickPlay.Tests/QuickPlay.Tests.csproj -c Debug
} finally {
    Pop-Location
}
