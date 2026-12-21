#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content -Raw (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.QuickPlayReleaseVersion
$publish = Join-Path $root 'installer/QuickPlay.Installer/obj/x64/Release/app-publish'
$stage = (New-Item -ItemType Directory (Join-Path $root "artifacts/check-$([guid]::NewGuid())")).FullName
$msi = Join-Path $root "Release/$version/QuickPlay-$version-x64.msi"
$portable = Join-Path $root "Release/$version/QuickPlay-$version-win-x64.exe"
$installer = New-Object -ComObject WindowsInstaller.Installer
$db = $installer.OpenDatabase($msi,0)
$view = $db.OpenView("SELECT Value FROM Property WHERE Property='ProductVersion'")
$view.Execute()
$actual = $view.Fetch().StringData(1)
$view.Close()
if ($version -ne $actual) { throw "ProductVersion: $actual" }
Write-Host "MSI ProductVersion $actual"
$view = $db.OpenView("SELECT Text FROM Control WHERE Type='ScrollableText'")
$view.Execute()
$license = $view.Fetch().StringData(1)
$view.Close()
if ($license.Trim() -ne (Get-Content -Raw (Join-Path $root 'installer/QuickPlay.Installer/LicenseAgreement.rtf')).Trim()) {
    throw 'Embedded license differs from the RTF source'
}
Write-Host 'PASS embedded license'
$extract = Join-Path $stage 'msi'
$process = Start-Process msiexec.exe -ArgumentList "/a ""$msi"" /qn TARGETDIR=""$extract"" /L*v ""$stage\admin.log""" -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode) { throw "Administrative extraction failed ($($process.ExitCode)). See $stage\admin.log" }
$binary = Get-ChildItem $extract -Filter 'QuickPlay.WinUI.exe' -Recurse
if (@($binary).Count -ne 1) { throw 'Expected exactly one installed app' }
$unpacked = Join-Path $stage 'portable'
$stream = [Reflection.Assembly]::LoadFile($portable).GetManifestResourceStream('application.zip')
$zip = [IO.Compression.ZipArchive]::new($stream)
try { [IO.Compression.ZipFileExtensions]::ExtractToDirectory($zip,$unpacked) }
finally { $zip.Dispose(); $stream.Dispose() }
$files = Get-ChildItem $publish -File -Recurse
foreach ($dir in $binary.DirectoryName,$unpacked) {
    foreach ($name in 'QuickPlay.WinUI.exe','QuickPlay.WinUI.dll','QuickPlay.Audio.dll','QuickPlay.Core.dll','QuickPlay.Waveform.dll') {
        if ((Get-Item (Join-Path $dir $name)).VersionInfo.FileVersion -ne $version) { throw "Version mismatch $dir/$name" }
    }
    foreach ($name in 'bass.dll','scripts/Install-Bass.ps1','coreclr.dll','PresentationFramework.dll','Wpf.Ui.dll','AvalonDock.dll','Fluent.dll','sv/QuickPlay.WinUI.resources.dll','es/QuickPlay.WinUI.resources.dll','LICENSE','THIRD-PARTY-NOTICES.md','MyLibrary.txt','Assets/QuickPlay.ico','Notices/Packages/AvalonDock.txt','Notices/Packages/Fluent.Ribbon.txt','Notices/Packages/WPF-UI.md') {
        if (!(Test-Path (Join-Path $dir $name))) { throw "Missing $dir/$name" }
    }
    if (Get-ChildItem $dir -File -Recurse | Where-Object Name -Match 'WindowsAppRuntime|Microsoft.WindowsAppSDK|Digi21|RibbonSpace|\.xbf$|\.pri$') { throw "Stale WinUI files: $dir" }
    foreach ($file in $files) {
        $other = Join-Path $dir ([IO.Path]::GetRelativePath($publish,$file.FullName))
        if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $other).Hash) { throw "Stale $other" }
    }
    Write-Host "PASS $($files.Count) file hashes and WPF resources in $dir"
}
Write-Host "Stage $stage"

# Run both delivered entry points against disposable profiles. Do not send to the user's player.
$music = (New-Item -ItemType Directory (Join-Path $stage 'Å äö # % &')).FullName
$wave = Join-Path $music 'Silence.wav'
$writer = [IO.BinaryWriter]::new([IO.File]::Create($wave))
try {
    $writer.Write([Text.Encoding]::ASCII.GetBytes('RIFF'))
    $writer.Write([int]160036)
    $writer.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt '))
    $writer.Write([int]16)
    $writer.Write([short]1)
    $writer.Write([short]1)
    $writer.Write([int]8000)
    $writer.Write([int]16000)
    $writer.Write([short]2)
    $writer.Write([short]16)
    $writer.Write([Text.Encoding]::ASCII.GetBytes('data'))
    $writer.Write([int]160000)
    $writer.Write([byte[]]::new(160000))
} finally { $writer.Dispose() }
$playlist = Join-Path $music 'Å % & #.m3u8'
[IO.File]::WriteAllText($playlist,"Silence.wav")
$m3u = Join-Path $music 'Upfront Club & Underground.m3u'
[IO.File]::WriteAllText($m3u,"Silence.wav")
function Wait-QuickPlaySource([string]$path,[string]$source) {
    for ($i=0; $i -lt 100; $i++) {
        if ((Test-Path -LiteralPath $path) -and (Get-Content -Raw -LiteralPath $path | ConvertFrom-Json).RootFolder -eq $source) { return }
        Start-Sleep -Milliseconds 200
    }
    throw "Timeout waiting for $source in $path"
}
foreach ($exe in $binary.FullName,$portable) {
    $data = Join-Path $stage ([IO.Path]::GetFileNameWithoutExtension($exe))
    $env:QUICKPLAY_DATA_ROOT = $data
    $state = Join-Path $data 'QuickPlay/playlist.json'
    $folderUri = 'quickplay://open?folder=' + [uri]::EscapeDataString($music)
    $listUri = 'quickplay://open?playlist=' + [uri]::EscapeDataString($playlist)
    $arg = if ($exe -eq $portable) { 'quickplay:"'+$playlist+'"' } else { '"quickplay:"'+$music+'""' }
    $app = Start-Process -FilePath $exe -ArgumentList $arg -WindowStyle Hidden -PassThru
    $player = $app
    try {
        if ($app.WaitForExit(900)) { throw "Early exit ($($app.ExitCode)) for $arg" }
        if ($exe -eq $portable) {
            Wait-QuickPlaySource $state $playlist
            $child = Get-CimInstance Win32_Process -Filter "ParentProcessId = $($app.Id) AND Name = 'QuickPlay.WinUI.exe'"
            $player = Get-Process -Id $child.ProcessId
            $arg = $folderUri
        } else {
            Wait-QuickPlaySource $state $music
            $arg = $listUri
        }
        $second = Start-Process -FilePath $binary.FullName -ArgumentList $arg -WindowStyle Hidden -PassThru
        if (!$second.WaitForExit(15000) -or $second.ExitCode) { throw 'Activation failed' }
        if ($exe -eq $portable) { Wait-QuickPlaySource $state $music } else { Wait-QuickPlaySource $state $playlist }
        $shortPath = if ($exe -eq $portable) { $m3u } else { $music }
        $short = Start-Process -FilePath $binary.FullName -ArgumentList ('"quickplay:"'+$shortPath+'""') -WindowStyle Hidden -PassThru
        if (!$short.WaitForExit(15000) -or $short.ExitCode) { throw 'Short activation failed' }
        Wait-QuickPlaySource $state $shortPath
        Write-Host "PASS startup and pipe: $exe"
    } finally {
        if (!$player.HasExited) { $null = $player.CloseMainWindow() }
        if (!$app.WaitForExit(10000)) { throw "Close failed: $($app.Id)" }
        Remove-Item Env:QUICKPLAY_DATA_ROOT
    }
    if ($app.ExitCode) { throw "Exit code $($app.ExitCode) for $exe" }
}
