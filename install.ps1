# Instala o BRstrap em %LOCALAPPDATA%\Programs\BRStrap e cria atalho no menu Iniciar.
param(
    [switch]$Desktop,
    [switch]$NoShortcut
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root 'dist\BRStrap.exe'

if (-not (Test-Path $exe)) {
    throw "dist\BRStrap.exe nao encontrado. Rode build.cmd primeiro."
}

$target = Join-Path $env:LOCALAPPDATA 'Programs\BRStrap'
$targetExe = Join-Path $target 'BRStrap.exe'

New-Item -ItemType Directory -Force -Path $target | Out-Null

if (-not ('BRStrapLink' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Runtime.InteropServices;

public static class BRStrapLink
{
    public delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumProc callback, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    // Asks a running BRstrap to run its normal exit cleanup (0x8001 is the
    // app's WM_APP + 1 message, needed when it is hidden in the tray).
    public static void RequestExit(int pid)
    {
        EnumWindows(delegate(IntPtr hwnd, IntPtr lParam)
        {
            uint owner;
            GetWindowThreadProcessId(hwnd, out owner);
            if (owner != (uint)pid) return true;
            StringBuilder title = new StringBuilder(128);
            GetWindowText(hwnd, title, title.Capacity);
            if (title.Length > 0 &&
                title.ToString().StartsWith("BRstrap", StringComparison.OrdinalIgnoreCase))
                PostMessage(hwnd, 0x8001, IntPtr.Zero, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath(IntPtr a, int b, IntPtr c, int d);
        void GetIDList(out IntPtr a); void SetIDList(IntPtr a);
        void GetDescription(IntPtr a, int b);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetWorkingDirectory(IntPtr a, int b);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetArguments(IntPtr a, int b);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetHotkey(out short a); void SetHotkey(short a);
        void GetShowCmd(out int a); void SetShowCmd(int a);
        void GetIconLocation(IntPtr a, int b, out int c);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string a, int b);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string a, int b);
        void Resolve(IntPtr a, int b);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string a);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid a);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string a, uint b);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string a, [MarshalAs(UnmanagedType.Bool)] bool b);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string a);
    }

    public static void Create(string link, string destination, string workDir, string description)
    {
        IShellLinkW shortcut = (IShellLinkW)new ShellLink();
        try
        {
            shortcut.SetPath(destination);
            shortcut.SetWorkingDirectory(workDir);
            shortcut.SetIconLocation(destination, 0);
            shortcut.SetDescription(description);
            ((IPersistFile)shortcut).Save(link, true);
        }
        finally { Marshal.FinalReleaseComObject(shortcut); }
    }
}
'@
}

$running = Get-Process -Name 'BRStrap' -ErrorAction SilentlyContinue
if ($running) {
    Write-Host '[*] fechando BRstrap em execucao'
    foreach ($proc in $running) { [BRStrapLink]::RequestExit($proc.Id) }
    $deadline = (Get-Date).AddSeconds(8)
    while ((Get-Date) -lt $deadline -and @($running | Where-Object { -not $_.HasExited }).Count -gt 0) {
        Start-Sleep -Milliseconds 150
    }
    $running | Where-Object { -not $_.HasExited } | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 400
}

# Replace only after the running app is gone; Windows keeps the exe locked
# until the old process fully exits, so retry briefly before failing.
$copied = $false
$copyError = $null
for ($attempt = 0; $attempt -lt 40 -and -not $copied; $attempt++) {
    try {
        Copy-Item $exe $targetExe -Force
        $copied = $true
    }
    catch {
        $copyError = $_
        Start-Sleep -Milliseconds 150
    }
}
if (-not $copied) {
    throw "nao foi possivel substituir $targetExe : $($copyError.Exception.Message)"
}
Write-Host "[*] instalado em $targetExe"

function New-Shortcut([string]$link, [string]$destination) {
    [BRStrapLink]::Create($link, $destination, $target, 'BRstrap - FastFlags para Roblox')
}

if (-not $NoShortcut) {
    $startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
    $oldLink = Join-Path $startMenu 'BR Strap.lnk'
    if (Test-Path $oldLink) { Remove-Item $oldLink -Force }

    $link = Join-Path $startMenu 'BRstrap.lnk'
    New-Shortcut $link $targetExe
    Write-Host "[*] atalho: $link"

    if ($Desktop) {
        $desktopLink = Join-Path ([Environment]::GetFolderPath('Desktop')) 'BRstrap.lnk'
        New-Shortcut $desktopLink $targetExe
        Write-Host "[*] atalho: $desktopLink"
    }
}

Write-Host '[*] pronto. Abra pelo menu Iniciar.'
