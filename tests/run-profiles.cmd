@echo off
rem Builds and runs tests\ProfilesTests.exe: switching profiles on and off against a made-up settings file in tests\scratch.
rem The real Windows Terminal settings are never touched (TERMINALTHEMES_TEST_ROOT redirects everything).
setlocal
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "ROOT=%~dp0.."
"%FW%\csc.exe" /nologo /target:exe /platform:x64 /main:ProfilesTests /out:"%~dp0ProfilesTests.exe" ^
  /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" ^
  /r:"%FW%\System.Web.Extensions.dll" /r:"%FW%\System.Drawing.dll" ^
  /r:"%ROOT%\lib\Microsoft.Web.WebView2.Core.dll" /r:"%ROOT%\lib\Microsoft.Web.WebView2.Wpf.dll" ^
  "%ROOT%\src\App.cs" "%ROOT%\src\Fx.cs" "%ROOT%\src\Ent*.cs" "%ROOT%\src\Picker.cs" "%ROOT%\src\Profiles.cs" "%ROOT%\src\Wt.cs" "%ROOT%\src\Explorer.cs" "%~dp0ProfilesTests.cs"
if errorlevel 1 exit /b 1
rem the tab launcher and a stand-in wsl.exe that only reports how it was started (the tests run the launcher with it)
if not exist "%~dp0scratch-tab" mkdir "%~dp0scratch-tab"
"%FW%\csc.exe" /nologo /target:exe /platform:x64 /out:"%~dp0scratch-tab\TerminalThemesTab.exe" "%ROOT%\src\Tab.cs"
if errorlevel 1 exit /b 1
"%FW%\csc.exe" /nologo /target:exe /platform:x64 /out:"%~dp0scratch-tab\wsl.exe" "%~dp0FakeWsl.cs"
if errorlevel 1 exit /b 1
set "TERMINALTHEMES_TEST_ROOT=%~dp0scratch"
"%~dp0ProfilesTests.exe"
exit /b %errorlevel%
