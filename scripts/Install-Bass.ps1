# Based on MyLibrary/Snippets/Install-Bass.ps1. Compatible with Windows PowerShell 5.1 and PowerShell 7.
[CmdletBinding()]
param(
    [string]$Destination = (Join-Path $PSScriptRoot '..\src\Bass\x64'),
    [string]$ArchivePath
)
$ErrorActionPreference = 'Stop'
$target = Join-Path $Destination 'bass.dll'
if (Test-Path -LiteralPath $target -PathType Leaf) { return }
$null = [IO.Directory]::CreateDirectory($Destination)
$work = Join-Path $Destination ('.bass-' + [guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($work)
try {
    if (!$ArchivePath) {
        $ArchivePath = Join-Path $work 'bass24.zip'
        Invoke-WebRequest -Uri 'https://www.un4seen.com/files/bass24.zip' -OutFile $ArchivePath -UseBasicParsing -TimeoutSec 45 -MaximumRedirection 0
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $dll = Join-Path $work 'bass.dll'
    $zip = [IO.Compression.ZipFile]::OpenRead($ArchivePath)
    try {
        $entry = $zip.GetEntry('x64/bass.dll')
        if (!$entry) { $entry = $zip.GetEntry('x64\bass.dll') }
        if (!$entry -or $entry.Length -gt 16MB) { throw 'Invalid BASS archive. Expected x64/bass.dll.' }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $dll)
    } finally { $zip.Dispose() }

    $bytes = [IO.File]::ReadAllBytes($dll)
    if ($bytes.Length -lt 64 -or [BitConverter]::ToUInt16($bytes,0) -ne 0x5a4d) { throw 'Not a Windows DLL.' }
    $pe = [BitConverter]::ToInt32($bytes,0x3c)
    if ($pe -lt 64 -or $pe -gt $bytes.Length-24 -or [BitConverter]::ToUInt32($bytes,$pe) -ne 0x4550 -or
        [BitConverter]::ToUInt16($bytes,$pe+4) -ne 0x8664 -or !([BitConverter]::ToUInt16($bytes,$pe+22) -band 0x2000)) {
        throw 'Expected an x64 DLL.'
    }
    $signature = Get-AuthenticodeSignature -LiteralPath $dll
    if ($signature.Status -ne 'Valid' -or
        $signature.SignerCertificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $false) -ne 'Un4seen Developments Ltd') {
        throw 'Expected a valid Un4seen Developments Ltd signature.'
    }

    # Same volume, atomic move without replacing an existing library.
    [IO.File]::Move($dll, $target)
    Write-Output "BASS x64 installed in $target"
} finally {
    foreach ($name in 'bass.dll','bass24.zip') {
        [IO.File]::Delete((Join-Path $work $name))
    }
    [IO.Directory]::Delete($work)
}
