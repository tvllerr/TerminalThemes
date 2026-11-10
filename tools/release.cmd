@echo off
rem Builds, runs the tests, and packs dist\TerminalWeather-<version>.zip (one TerminalWeather folder inside). Prints the zip's SHA-256.
setlocal
set "ROOT=%~dp0.."
call "%ROOT%\build.cmd" || exit /b 1
call "%ROOT%\tests\run.cmd" >nul || (echo The settings editor tests failed & exit /b 1)
call "%ROOT%\tests\run-profiles.cmd" >nul || (echo The profile switching tests failed & exit /b 1)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0pack.ps1" || exit /b 1
