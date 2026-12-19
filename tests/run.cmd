@echo off
rem Builds and runs the tests (Tests.exe). Exits with the tests' exit code.
setlocal enabledelayedexpansion
cd /d "%~dp0\.."
set RES=
for %%f in (lang\*.txt) do set RES=!RES! /resource:%%f,lang.%%~nf.txt
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /out:tests\Tests.exe /main:GearBattery.Tests.Program /r:System.Windows.Forms.dll /r:System.Drawing.dll !RES! src\*.cs tests\*.cs
if errorlevel 1 exit /b 1
tests\Tests.exe
