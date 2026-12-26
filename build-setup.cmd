@echo off
setlocal
cd /d "%~dp0"

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF
set SYS=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319

if not exist "%CSC%" (
    echo [x] csc.exe not found - .NET Framework 4.x is required.
    exit /b 1
)

if not exist dist\BRStrap.exe (
    echo [x] dist\BRStrap.exe missing - run build.cmd first.
    exit /b 1
)

if not exist dist mkdir dist

echo [*] building BRstrap-Setup-3.0.exe
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /debug- /filealign:512 /warn:4 ^
  /out:dist\BRstrap-Setup-3.0.exe ^
  /win32icon:app.ico ^
  /win32manifest:app.manifest ^
  /resource:dist\BRStrap.exe,BRStrapPayload ^
  /resource:assets\mark.png ^
  /resource:assets\logo.png ^
  /resource:app.ico ^
  /r:"%WPF%\PresentationFramework.dll" ^
  /r:"%WPF%\PresentationCore.dll" ^
  /r:"%WPF%\WindowsBase.dll" ^
  /r:"%WPF%\UIAutomationProvider.dll" ^
  /r:"%WPF%\UIAutomationTypes.dll" ^
  /r:"%SYS%\System.Xaml.dll" ^
  /r:System.dll /r:System.Core.dll ^
  Core\Locale.cs Installer\SetupInfo.cs AppIcon.cs UI\Palette.cs Installer\Setup.cs

if errorlevel 1 (
    echo [x] setup build failed
    exit /b 1
)

echo [*] setup selftest
dist\BRstrap-Setup-3.0.exe --selftest
if errorlevel 1 (
    echo [x] setup selftest failed
    exit /b 1
)

echo [*] done - dist\BRstrap-Setup-3.0.exe
