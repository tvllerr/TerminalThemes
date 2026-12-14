# Packs the built app\ folder into dist\TerminalThemes-<version>.zip. release.cmd runs this after building and testing.
# -Name sets the zip's name instead (the GitHub release workflow passes TerminalThemes-<tag>).
param([string]$Name)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $root 'app'
$version = (Get-Item (Join-Path $app 'TerminalThemes.exe')).VersionInfo.FileVersion -replace '\.0$', ''
$files = 'TerminalThemes.exe', 'TerminalThemesTab.exe', 'picker.html', 'presets.json', 'weather.ico',
         'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.Wpf.dll', 'WebView2Loader.dll',
         'README.md', 'LICENSE.txt', 'WebView2-LICENSE.txt', 'Uninstall.cmd'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
if (-not $Name) { $Name = "TerminalThemes-$version" }
$zip = Join-Path $dist "$Name.zip"
if (Test-Path $zip) { Remove-Item $zip }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$out = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
  foreach ($f in $files) {   # entry names with forward slashes, so every unzip tool makes the folder
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($out, (Join-Path $app $f), "TerminalThemes/$f", [IO.Compression.CompressionLevel]::Optimal)
  }
} finally { $out.Dispose() }
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
"{0}  ({1:N0} KB)`nSHA-256 {2}" -f $zip, ((Get-Item $zip).Length / 1KB), $hash
