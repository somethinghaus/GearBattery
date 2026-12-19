@echo off
rem Compila o GearBattery.exe com o compilador C# que vem com o Windows (.NET Framework 4).
rem As línguas (lang\*.txt) ficam embutidas no .exe.
rem "build.cmd dev" junta as ferramentas de teste (--uitest, --langcheck); o exe publicado não as leva.
setlocal enabledelayedexpansion
cd /d "%~dp0"
set RES=
set DEF=
if /i "%~1"=="dev" set DEF=/define:DEVTOOLS
for %%f in (lang\*.txt) do set RES=!RES! /resource:%%f,lang.%%~nf.txt
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu ^
  /out:GearBattery.exe /main:GearBattery.App /r:System.Windows.Forms.dll /r:System.Drawing.dll !DEF! !RES! src\*.cs
