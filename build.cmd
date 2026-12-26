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

if not exist offsets.json (
    echo [x] offsets.json missing - drop the current offsets file next to build.cmd
    exit /b 1
)

if not exist app.ico (
    echo [*] generating app.ico
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-icon.ps1
    if errorlevel 1 (
        echo [x] icon generation failed
        exit /b 1
    )
)

if not exist dist mkdir dist

set SOURCES=AssemblyInfo.cs AppIcon.cs Program.cs Core\Json.cs Core\Catalog.cs Core\Library.cs Core\Locale.cs Core\ClientSettings.cs Core\RobloxClient.cs Core\VersionCatalog.cs Core\ExecutorWatch.cs Core\MemoryApply.cs Core\MemoryFlags.cs Core\GlobalSettings.cs Core\DisplayMode.cs Core\PerformanceDisplay.cs Core\SystemTweaks.cs Core\PresetMode.cs Core\BrExtras.cs Core\AppState.cs Core\AppUpdater.cs Core\RobloxProfile.cs Core\DiscordPresence.cs Core\Assistant.cs UI\Palette.cs UI\GifPlayer.cs UI\Backdrop.cs UI\Dialogs.cs UI\LanguageDialog.cs UI\ImportWindow.cs UI\DashboardView.cs UI\FlagsView.cs UI\PresetsView.cs UI\CustomizationView.cs UI\ColorPickerDialog.cs UI\SettingsView.cs UI\LogsView.cs UI\SupportView.cs UI\UpdateView.cs UI\AssistantView.cs UI\MainWindow.cs

echo [*] building BRStrap.exe
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /debug- /filealign:512 /warn:4 ^
  /out:dist\BRStrap.exe ^
  /win32icon:app.ico ^
  /win32manifest:app.manifest ^
  /resource:offsets.json ^
  /resource:app.ico ^
  /resource:assets\logo.png ^
  /resource:assets\mark.png ^
  /resource:presets\br-1-10ms.json,BRStrap.Presets.br-1-10ms.json ^
  /resource:presets\br-11-49ms.json,BRStrap.Presets.br-11-49ms.json ^
  /resource:presets\br-50ms-plus.json,BRStrap.Presets.br-50ms-plus.json ^
  /resource:presets\br-preset-gk.json,BRStrap.Presets.br-preset-gk.json ^
  /resource:assets\server-blr.png ^
  /resource:assets\server-dr.png ^
  /resource:assets\server-sr.png ^
  /r:"%WPF%\PresentationFramework.dll" ^
  /r:"%WPF%\PresentationCore.dll" ^
  /r:"%WPF%\WindowsBase.dll" ^
  /r:"%WPF%\UIAutomationProvider.dll" ^
  /r:"%WPF%\UIAutomationTypes.dll" ^
  /r:"%SYS%\System.Xaml.dll" ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  %SOURCES%

if errorlevel 1 (
    echo [x] build failed
    exit /b 1
)

echo [*] selftest
dist\BRStrap.exe --selftest
if errorlevel 1 (
    echo [x] selftest failed
    exit /b 1
)

if exist build-setup.cmd (
    call build-setup.cmd
    if errorlevel 1 exit /b 1
)

echo [*] done - dist\BRStrap.exe
