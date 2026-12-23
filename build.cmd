@echo off
rem Builds build\stuckat60.exe with the compiler that is part of Windows.
setlocal
cd /d "%~dp0"
set net=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist build mkdir build
"%net%\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /win32manifest:src\app.manifest /out:build\stuckat60.exe ^
  /r:System.Management.dll /r:System.Xaml.dll /r:"%net%\WPF\WindowsBase.dll" /r:"%net%\WPF\PresentationCore.dll" /r:"%net%\WPF\PresentationFramework.dll" ^
  src\App.cs src\Displays.cs src\Edid.cs src\Diagnosis.cs
