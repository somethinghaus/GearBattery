@echo off
rem Compila o GearBattery.exe com o compilador C# que vem com o Windows (.NET Framework 4).
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu ^
  /out:GearBattery.exe /main:GearBattery.App /r:System.Windows.Forms.dll /r:System.Drawing.dll src\*.cs
