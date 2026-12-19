@echo off
rem Compila e corre os testes (Tests.exe). Sai com o código de saída dos testes.
cd /d "%~dp0\.."
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /out:tests\Tests.exe /main:GearBattery.Tests.Program /r:System.Windows.Forms.dll /r:System.Drawing.dll src\*.cs tests\*.cs
if errorlevel 1 exit /b 1
tests\Tests.exe
