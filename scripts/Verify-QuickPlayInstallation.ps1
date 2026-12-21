[CmdletBinding()]
param([string]$Playlist)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
[xml]$versionProps = Get-Content -LiteralPath (Join-Path $projectRoot 'Directory.Build.props')
$expectedVersion = [string]$versionProps.Project.PropertyGroup.QuickPlayReleaseVersion
if ([string]::IsNullOrWhiteSpace($expectedVersion)) {
    throw 'QuickPlayReleaseVersion is missing from Directory.Build.props.'
}

$uninstallRoots = @(
    'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall',
    'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
)
$products = foreach ($root in $uninstallRoots) {
    if (-not (Test-Path -LiteralPath $root)) {
        continue
    }

    foreach ($key in Get-ChildItem -LiteralPath $root) {
        $product = Get-ItemProperty -LiteralPath $key.PSPath
        if ($product.DisplayName -eq 'QuickPlay') {
            [pscustomobject]@{
                ProductCode = $key.PSChildName
                Version = [string]$product.DisplayVersion
                Icon = [string]$product.DisplayIcon
            }
        }
    }
}

if (@($products).Count -ne 1) {
    $found = @($products | ForEach-Object { "$($_.ProductCode) $($_.Version)" }) -join ', '
    throw "Expected one installed QuickPlay product, found $(@($products).Count): $found"
}
if ($products[0].Version -ne $expectedVersion) {
    throw "Installed MSI version $($products[0].Version) does not match $expectedVersion."
}

$icon = ($products[0].Icon -replace ',\s*-?\d+$','').Trim('"')
if (!$icon) {
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $icon = [Environment]::ExpandEnvironmentVariables($installer.ProductInfo($products[0].ProductCode,'ProductIcon'))
}
if (!$icon -or !(Test-Path -LiteralPath $icon -PathType Leaf)) { throw "Missing installed DisplayIcon: $icon" }
if ((Get-FileHash -LiteralPath $icon).Hash -ne (Get-FileHash (Join-Path $projectRoot 'src/QuickPlay.WinUI/Assets/QuickPlay.ico')).Hash) {
    throw "DisplayIcon differs from QuickPlay.ico: $icon"
}
Write-Host "PASS Programs and Features icon $icon"
$installDirectory = Join-Path $env:LOCALAPPDATA 'Programs\QuickPlay'
$applicationFiles = @(
    'QuickPlay.WinUI.exe',
    'QuickPlay.WinUI.dll',
    'QuickPlay.Core.dll',
    'QuickPlay.Audio.dll',
    'QuickPlay.Waveform.dll'
)

foreach ($name in $applicationFiles) {
    $path = Join-Path $installDirectory $name
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Required installed file is missing: $path"
    }

    $actualVersion = (Get-Item -LiteralPath $path).VersionInfo.FileVersion
    if ($actualVersion -ne $expectedVersion) {
        throw "$name has file version $actualVersion; expected $expectedVersion."
    }
}

Write-Host "PASS: one QuickPlay $expectedVersion product is installed and every QuickPlay assembly is current."

if ($Playlist) {
    $path = (Resolve-Path -LiteralPath $Playlist).Path
    $exe = Join-Path $installDirectory 'QuickPlay.WinUI.exe'
    $handler = [Microsoft.Win32.Registry]::ClassesRoot.OpenSubKey('quickplay\shell\open\command')
    try {
        if (!$handler -or $handler.GetValue('') -ne ('"' + $exe + '" "%1"')) {
            throw 'Unexpected quickplay protocol handler'
        }
    } finally { if ($handler) { $handler.Dispose() } }
    $originalRoot = $env:QUICKPLAY_DATA_ROOT
    $player = $null
    try {
        $env:QUICKPLAY_DATA_ROOT = (New-Item -ItemType Directory (Join-Path $projectRoot "artifacts/uri-test-$([guid]::NewGuid())")).FullName
        $state = Join-Path $env:QUICKPLAY_DATA_ROOT 'QuickPlay/playlist.json'
        $start = [Diagnostics.ProcessStartInfo]::new('quickplay:"' + $path + '"')
        $start.UseShellExecute = $true
        $player = [Diagnostics.Process]::Start($start)
        if (!$player -or $player.Path -ne $exe) { throw 'Windows did not launch the installed QuickPlay' }
        for ($i=0; $i -lt 150 -and !$player.HasExited -and !(Test-Path -LiteralPath $state); $i++) {
            Start-Sleep -Milliseconds 200
        }
        $queue = Get-Content -Raw -LiteralPath $state | ConvertFrom-Json
        if ($queue.RootFolder -ne $path -or !$queue.Tracks.Count) { throw 'Wrong or empty playlist' }
        Write-Host "PASS Windows opened $path ($($queue.Tracks.Count) tracks)"
    } finally {
        $env:QUICKPLAY_DATA_ROOT = $originalRoot
        if ($player -and !$player.HasExited -and $player.Path -eq $exe) {
            $null = $player.CloseMainWindow()
            if (!$player.WaitForExit(10000)) { throw "Test player did not exit: $($player.Id)" }
        }
    }
}
