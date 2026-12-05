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
    $running | Stop-Process -Force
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
