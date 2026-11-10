@echo off
rem Builds tests\WtTests.exe from src\Wt.cs + tests\WtTests.cs with the C# compiler that ships with Windows, then runs it.
set FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
"%FW%\csc.exe" /nologo /noconfig /target:exe /out:"%~dp0WtTests.exe" /r:System.dll /r:System.Core.dll "%~dp0..\src\Wt.cs" "%~dp0WtTests.cs"
if errorlevel 1 exit /b 1
"%~dp0WtTests.exe"
exit /b %errorlevel%
