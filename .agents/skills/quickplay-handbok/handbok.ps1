#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot/../../.."
$content = (ConvertFrom-Markdown -LiteralPath "$root/docs/Anvandarhandbok.md").Html
$template = Get-Content -Raw "$PSScriptRoot/mall.html"
if (!$content -or !$template.Contains('{{CONTENT}}')) { throw 'Handbok eller mall saknas' }
New-Item -ItemType Directory -Force "$root/artifacts" | Out-Null
$template.Replace('{{CONTENT}}', $content) | Set-Content -Encoding utf8 "$root/artifacts/Handbok_sv.html"
Get-Item "$root/artifacts/Handbok_sv.html"
