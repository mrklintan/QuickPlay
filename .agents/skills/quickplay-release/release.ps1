#requires -Version 7.0
param([switch]$ListOnly, [switch]$Replace)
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
    if (!$ListOnly -and !(Test-Path src/Bass/x64/bass.dll -PathType Leaf)) {
        $answer = Read-Host 'bass.dll saknas. Hämta BASS x64 från www.un4seen.com och installera i src/Bass/x64? [j/N]'
        if ($answer -notmatch '^(j|ja|y|yes)$') { throw 'Release avbruten. BASS behövs för uppspelning.' }
        & ./scripts/Install-Bass.ps1
    }
    $version = ([xml](Get-Content -Raw Directory.Build.props)).Project.PropertyGroup.QuickPlayReleaseVersion
    $target = "Release/$version"
    $msi = "installer/QuickPlay.Installer/bin/x64/Release/en-US/QuickPlay-$version-x64.msi"
    $exe = "artifacts/QuickPlay-$version-win-x64.exe"
    if (!$ListOnly) {
        if (Get-Process QuickPlay.WinUI -ErrorAction SilentlyContinue) { throw 'Stäng QuickPlay först.' }
        foreach ($file in $msi,$exe) {
            if (!$Replace -and (Test-Path (Join-Path $target (Split-Path $file -Leaf)))) { throw "Paket finns redan i $target" }
        }
    }
    Invoke-BuildStep dotnet run --project tests/QuickPlay.Tests/QuickPlay.Tests.csproj -c Release
    Invoke-BuildStep dotnet run --project tests/QuickPlay.Wpf.Tests -c Release
    Invoke-BuildStep dotnet build installer/QuickPlay.Installer/QuickPlay.Installer.wixproj -c Release '-p:Platform=x64' '-t:Rebuild'
    Invoke-BuildStep pwsh -NoProfile -File scripts/Build-Portable.ps1
    Write-Host "Leverans till $target"
    if ($ListOnly) { return }
    if ((Get-Item $exe).VersionInfo.FileVersion -ne $version) { throw 'Fel version på startaren' }
    $null = Get-Item $msi
    New-Item -ItemType Directory -Force $target | Out-Null
    foreach ($file in $msi,$exe) {
        $copy = Copy-Item -LiteralPath $file -Destination $target -PassThru
        if ((Get-FileHash $file).Hash -ne (Get-FileHash $copy.FullName).Hash) { throw "Kopieringsfel för $file" }
        $copy.FullName
    }
} finally {
    Pop-Location
}
