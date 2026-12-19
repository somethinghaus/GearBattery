@echo off
rem Compila o BatteryTray.exe com o compilador C# que vem com o Windows (.NET Framework 4).
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu ^
  /out:BatteryTray.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll src\BatteryTray.cs
