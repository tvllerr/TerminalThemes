@echo off
rem Removes Terminal Themes from this PC:
rem   1. every themed terminal profile goes back to how it was, the Start menu entry goes (TerminalThemes.exe --uninstall)
rem   2. the saved looks, presets and settings backups are deleted (the TerminalThemes folder in the local app-data folder)
rem   3. the program's own files in this folder are deleted, and the folder too when nothing else is in it
rem Only the files that came in the zip are deleted here, by name: anything else you keep in this folder stays.
rem "Uninstall.cmd /y" does not ask and does not wait for a key.
setlocal
set "HERE=%~dp0"
set "DIR=%HERE:~0,-1%"
set "DATA="
if defined LOCALAPPDATA set "DATA=%LOCALAPPDATA%\TerminalThemes"
rem the program's tests point it at a made-up folder with this variable; follow it, so both always mean the same folder
if defined TERMINALTHEMES_TEST_ROOT set "DATA=%TERMINALTHEMES_TEST_ROOT%\TerminalThemes"
set "ASK=1"
if /i "%~1"=="/y" set "ASK="
set "TRIES=0"
title Uninstall Terminal Themes

if exist "%HERE%TerminalThemes.exe" goto ask
echo TerminalThemes.exe is not in this folder, so there is nothing to uninstall from here.
echo If you opened this from inside the zip: extract the whole folder first.
if defined ASK pause
exit /b 1

:ask
echo This removes Terminal Themes from this PC:
echo   - your terminal profiles go back to how they were
echo   - the Start menu entry is removed
echo   - your saved looks and presets are deleted:  "%DATA%"
echo   - the program files are deleted:  "%DIR%"
echo.
if not defined ASK goto profiles
choice /c YN /n /m "Remove Terminal Themes? [Y/N] "
if errorlevel 2 exit /b 0

:profiles
echo.
echo Switching the terminal profiles back...
start "" /wait "%HERE%TerminalThemes.exe" --uninstall
if errorlevel 1 goto failed
rem leave this folder, or it could not be removed at the end
cd /d "%SystemRoot%"

rem the launcher is in use for as long as a themed terminal tab is open: it goes first, and nothing else is deleted before it is gone
:tab
if exist "%HERE%TerminalThemesTab.exe" del /f /q "%HERE%TerminalThemesTab.exe" >nul 2>&1
if not exist "%HERE%TerminalThemesTab.exe" goto data
if defined ASK goto tabask
set /a TRIES+=1
if %TRIES% gtr 10 goto busy
ping -n 2 127.0.0.1 >nul
goto tab
:tabask
echo.
echo A themed terminal is still open, so its files cannot be deleted yet.
echo Close every terminal window that was opened with a theme, then press a key here.
echo (Your profiles are already back to normal: new terminals open without a theme.)
pause >nul
goto tab

:data
if not defined DATA goto files
if exist "%DATA%" rd /s /q "%DATA%" >nul 2>&1
if not exist "%DATA%" goto files
ping -n 3 127.0.0.1 >nul
rd /s /q "%DATA%" >nul 2>&1

:files
for %%F in (TerminalThemes.exe picker.html presets.json weather.ico Microsoft.Web.WebView2.Core.dll Microsoft.Web.WebView2.Wpf.dll WebView2Loader.dll README.md LICENSE.txt WebView2-LICENSE.txt) do (
  if exist "%HERE%%%F" del /f /q "%HERE%%%F" >nul 2>&1
)
set "LEFT="
if exist "%HERE%TerminalThemes.exe" set "LEFT=1"
if defined DATA if exist "%DATA%" set "LEFT=1"
echo.
if defined LEFT goto partly
echo Terminal Themes is removed.
goto done
:partly
echo Terminal Themes is switched off everywhere, but some of its files were in use and are still there.
echo Delete them by hand later:
if exist "%HERE%TerminalThemes.exe" echo   "%DIR%"
if defined DATA if exist "%DATA%" echo   "%DATA%"
:done
if defined ASK pause
rem this file deletes itself last, then the folder if it is empty now
(goto) 2>nul & del /f /q "%~f0" >nul 2>&1 & rd "%DIR%" >nul 2>&1 & ver >nul

:failed
echo.
echo Terminal Themes could not be switched off for every profile, so nothing was deleted.
echo Close the Windows Terminal settings, then run Uninstall again.
if defined ASK pause
exit /b 1

:busy
echo.
echo A themed terminal is still open, so the program files were not deleted. Nothing else was deleted either.
echo Your profiles are back to normal. Close the themed terminals and run Uninstall again.
exit /b 2
