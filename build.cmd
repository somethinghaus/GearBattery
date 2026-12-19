@echo off
rem Compila o GearBattery.exe com o compilador C# que vem com o Windows (.NET Framework 4).
rem As línguas (lang\*.txt) ficam embutidas no .exe.
setlocal enabledelayedexpansion
cd /d "%~dp0"
set RES=
for %%f in (lang\*.txt) do set RES=!RES! /resource:%%f,lang.%%~nf.txt
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu ^
  /out:GearBattery.exe /main:GearBattery.App /r:System.Windows.Forms.dll /r:System.Drawing.dll !RES! src\*.cs
