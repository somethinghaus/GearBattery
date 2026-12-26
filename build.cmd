@echo off
rem Builds GearBattery.exe with the C# compiler that ships with Windows (.NET Framework 4).
rem The languages (lang\*.txt) are embedded in the .exe.
rem "build.cmd dev" adds the test tools (--uitest, --langcheck); the published exe does not include them.
setlocal enabledelayedexpansion
cd /d "%~dp0"
set RES=
set DEF=
if /i "%~1"=="dev" set DEF=/define:DEVTOOLS
for %%f in (lang\*.txt) do set RES=!RES! /resource:%%f,lang.%%~nf.txt
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu ^
  /out:GearBattery.exe /win32icon:res\gearbattery.ico /main:GearBattery.App /r:System.Windows.Forms.dll /r:System.Drawing.dll !DEF! !RES! src\*.cs
