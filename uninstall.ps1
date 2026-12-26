# Remove o BRstrap. -Purge apaga tambem flags, presets, backups e log.
param(
    [switch]$Purge
)

$ErrorActionPreference = 'Stop'

$target = Join-Path $env:LOCALAPPDATA 'Programs\BRStrap'
$data = Join-Path $env:LOCALAPPDATA 'BRStrap'

$running = Get-Process -Name 'BRStrap' -ErrorAction SilentlyContinue
if ($running) {
    Write-Host '[*] fechando BRstrap em execucao'

    # Ask the app to run its normal exit cleanup first (restores Roblox
    # settings and Windows tweaks, cleans ClientAppSettings). A hidden tray
    # window ignores CloseMainWindow, so send its exit message directly.
    if (-not ('BRStrapShutdown' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Runtime.InteropServices;

public static class BRStrapShutdown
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
}
'@
    }

    foreach ($proc in $running) { [BRStrapShutdown]::RequestExit($proc.Id) }
    $deadline = (Get-Date).AddSeconds(8)
    while ((Get-Date) -lt $deadline -and @($running | Where-Object { -not $_.HasExited }).Count -gt 0) {
        Start-Sleep -Milliseconds 150
    }
    $running | Where-Object { -not $_.HasExited } | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 400
}

$links = @(
    (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\BRstrap.lnk'),
    (Join-Path ([Environment]::GetFolderPath('Desktop')) 'BRstrap.lnk'),
    (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\BR Strap.lnk'),
    (Join-Path ([Environment]::GetFolderPath('Desktop')) 'BR Strap.lnk')
)

foreach ($link in $links) {
    if (Test-Path $link) {
        Remove-Item $link -Force
        Write-Host "[*] atalho removido: $link"
    }
}

if (Test-Path $target) {
    Remove-Item $target -Recurse -Force
    Write-Host "[*] removido: $target"
}

if ($Purge) {
    if (Test-Path $data) {
        Remove-Item $data -Recurse -Force
        Write-Host "[*] dados removidos: $data"
    }
} else {
    Write-Host "[*] dados mantidos em $data (use -Purge para apagar)"
}

Write-Host '[*] pronto.'
