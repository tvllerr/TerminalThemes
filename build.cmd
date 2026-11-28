@echo off
rem Builds Terminal Themes into the app\ folder with the C# compiler that ships with Windows. Nothing to install.
rem The first build downloads Microsoft's WebView2 files (three small DLLs for the picker window) into lib\.
setlocal
set "ROOT=%~dp0"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "OUT=%ROOT%app"
if not exist "%FW%\csc.exe" (echo The .NET Framework compiler was not found at %FW% & exit /b 1)
if not exist "%ROOT%lib\Microsoft.Web.WebView2.Core.dll" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT%tools\get-webview2.ps1" || exit /b 1
)
if not exist "%OUT%" mkdir "%OUT%"

"%FW%\csc.exe" /nologo /target:winexe /optimize+ /platform:x64 /win32icon:"%ROOT%assets\weather.ico" /out:"%OUT%\TerminalThemes.exe" ^
  /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" ^
  /r:"%FW%\System.Web.Extensions.dll" /r:"%FW%\System.Drawing.dll" ^
  /r:"%ROOT%lib\Microsoft.Web.WebView2.Core.dll" /r:"%ROOT%lib\Microsoft.Web.WebView2.Wpf.dll" ^
  "%ROOT%src\App.cs" "%ROOT%src\Fx.cs" "%ROOT%src\Ent*.cs" "%ROOT%src\Picker.cs" "%ROOT%src\Profiles.cs" "%ROOT%src\Wt.cs" "%ROOT%src\Explorer.cs" || exit /b 1

"%FW%\csc.exe" /nologo /target:exe /optimize+ /platform:x64 /win32icon:"%ROOT%assets\weather.ico" /out:"%OUT%\TerminalThemesTab.exe" "%ROOT%src\Tab.cs" || exit /b 1

for %%F in (picker.html presets.json weather.ico Uninstall.cmd) do copy /y "%ROOT%assets\%%F" "%OUT%\" >nul || exit /b 1
for %%F in (Microsoft.Web.WebView2.Core.dll Microsoft.Web.WebView2.Wpf.dll WebView2Loader.dll WebView2-LICENSE.txt) do copy /y "%ROOT%lib\%%F" "%OUT%\" >nul || exit /b 1
copy /y "%ROOT%LICENSE" "%OUT%\LICENSE.txt" >nul
copy /y "%ROOT%README.md" "%OUT%\README.md" >nul
echo Built %OUT%
