# Instala o BR Strap em %LOCALAPPDATA%\Programs\BRStrap e cria atalho no menu Iniciar.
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

$running = Get-Process -Name 'BRStrap' -ErrorAction SilentlyContinue
if ($running) {
    Write-Host '[*] fechando BR Strap em execucao'
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 400
}

Copy-Item $exe $targetExe -Force
Write-Host "[*] instalado em $targetExe"

function New-Shortcut([string]$link, [string]$destination) {
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($link)
    $shortcut.TargetPath = $destination
    $shortcut.WorkingDirectory = $target
    $shortcut.IconLocation = "$destination,0"
    $shortcut.Description = 'BR Strap - FastFlags para Roblox'
    $shortcut.Save()
}

if (-not $NoShortcut) {
    $startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
    $link = Join-Path $startMenu 'BR Strap.lnk'
    New-Shortcut $link $targetExe
    Write-Host "[*] atalho: $link"

    if ($Desktop) {
        $desktopLink = Join-Path ([Environment]::GetFolderPath('Desktop')) 'BR Strap.lnk'
        New-Shortcut $desktopLink $targetExe
        Write-Host "[*] atalho: $desktopLink"
    }
}

Write-Host '[*] pronto. Abra pelo menu Iniciar.'
