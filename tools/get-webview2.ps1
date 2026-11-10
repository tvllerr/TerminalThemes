# Downloads Microsoft's WebView2 SDK package from nuget.org (a pinned version, checked against a known SHA-256)
# and puts the three DLLs the picker window needs, plus their license, into lib\. build.cmd runs this once.
$ErrorActionPreference = 'Stop'
$version = '1.0.4258.31'
$sha256  = '56f7f4b8bf9aee4b8efefbbdd4f67d5f74ebd1b100ed0806da71bf76af481aa9'
$lib = Join-Path (Split-Path $PSScriptRoot -Parent) 'lib'
$zip = Join-Path $env:TEMP "webview2-$version.zip"
New-Item -ItemType Directory -Force $lib | Out-Null
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Write-Host "Downloading Microsoft.Web.WebView2 $version from nuget.org ..."
Invoke-WebRequest -UseBasicParsing "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile $zip
$got = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
if ($got -ne $sha256) { Remove-Item $zip; throw "The download does not match the expected file (SHA-256 $got). Nothing was installed." }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$pkg = [IO.Compression.ZipFile]::OpenRead($zip)
try {
  $want = @{
    'lib/net462/Microsoft.Web.WebView2.Core.dll'     = 'Microsoft.Web.WebView2.Core.dll'
    'lib/net462/Microsoft.Web.WebView2.Wpf.dll'      = 'Microsoft.Web.WebView2.Wpf.dll'
    'runtimes/win-x64/native/WebView2Loader.dll'     = 'WebView2Loader.dll'
    'LICENSE.txt'                                    = 'WebView2-LICENSE.txt'
  }
  foreach ($e in $pkg.Entries) {
    if ($want.ContainsKey($e.FullName)) { [IO.Compression.ZipFileExtensions]::ExtractToFile($e, (Join-Path $lib $want[$e.FullName]), $true) }
  }
} finally { $pkg.Dispose() }
Remove-Item $zip
foreach ($f in $want.Values) { if (-not (Test-Path (Join-Path $lib $f))) { throw "Missing $f in the package." } }
Write-Host "WebView2 files are in $lib"
