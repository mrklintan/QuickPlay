$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content -Raw (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.QuickPlayReleaseVersion
$publish = Join-Path $root 'installer/QuickPlay.Installer/obj/x64/Release/app-publish'
if ((Get-Item (Join-Path $publish 'QuickPlay.WinUI.exe')).VersionInfo.FileVersion -ne $version) { throw 'Rebuild the Release x64 MSI first.' }
$output = New-Item -ItemType Directory -Force (Join-Path $root 'artifacts')
$exe = Join-Path $output.FullName "QuickPlay-$version-win-x64.exe"
$temp = New-Item -ItemType Directory (Join-Path $env:TEMP ([guid]::NewGuid()))
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = Join-Path $temp.FullName 'application.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($publish, $zip)
    $info = Join-Path $temp.FullName 'Version.cs'
    [IO.File]::WriteAllText($info, "[assembly:System.Reflection.AssemblyFileVersion(`"$version`")]")
    & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:winexe /platform:x64 "/out:$exe" "/win32icon:$root\src\QuickPlay.WinUI\Assets\QuickPlay.ico" "/resource:$zip,application.zip" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Windows.Forms.dll "$root\tools\PortableLauncher.cs" $info
    if ($LASTEXITCODE) { throw "Compiler failed ($LASTEXITCODE)" }
    Get-Item $exe
} finally {
    $temp | Remove-Item -Recurse -Force
}
