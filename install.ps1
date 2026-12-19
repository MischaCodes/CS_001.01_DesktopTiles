<#
.SYNOPSIS
    Installiert oder entfernt DesktopTiles fuer den aktuellen Benutzer (ohne Administratorrechte).

.DESCRIPTION
    Installieren: baut die Release-Version (dotnet publish), kopiert sie nach
    %LOCALAPPDATA%\Programs\DesktopTiles, legt eine Startmenue-Verknuepfung an und startet auf Wunsch.
    Deinstallieren (-Uninstall): beendet das Programm und entfernt Programmordner, Verknuepfungen
    und Autostart. Die Daten (C#_001.01_DesktopTiles) bleiben erhalten, ausser mit -RemoveData.
    Mit -WhatIf wird nur angezeigt, was passieren wuerde.

.EXAMPLE
    .\install.ps1
    Baut und installiert mit Startmenue-Verknuepfung.

.EXAMPLE
    .\install.ps1 -DesktopShortcut -Autostart -Start
    Zusaetzlich Desktop-Verknuepfung, Autostart und Programmstart.

.EXAMPLE
    .\install.ps1 -Uninstall -RemoveData -WhatIf
    Zeigt, was eine vollstaendige Deinstallation entfernen wuerde.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\DesktopTiles'),
    [switch]$Uninstall,
    [switch]$NoBuild,          # vorhandenen Ordner "publish" verwenden statt neu zu bauen
    [switch]$NoStartMenu,
    [switch]$DesktopShortcut,
    [switch]$Autostart,
    [switch]$Start,
    [switch]$RemoveData        # nur mit -Uninstall: auch den Datenordner loeschen
)

$ErrorActionPreference = 'Stop'
$App      = 'DesktopTiles'
$Exe      = 'DesktopTiles.exe'
$Project  = 'src\DesktopTiles\DesktopTiles.csproj'
$DataName = 'C#_001.01_DesktopTiles'
$Root     = $PSScriptRoot
$InstallDir = [IO.Path]::GetFullPath($InstallDir)

$StartMenuLnk = Join-Path ([Environment]::GetFolderPath('Programs')) "$App.lnk"
$DesktopLnk   = Join-Path ([Environment]::GetFolderPath('Desktop')) "$App.lnk"
$StartupLnk   = Join-Path ([Environment]::GetFolderPath('Startup')) "$App.lnk"
$RunKey       = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

function Get-DataDir {
    $base = $env:MWG_DATASPACE
    if ([string]::IsNullOrWhiteSpace($base)) { $base = 'D:\Dataspace' }
    Join-Path $base $DataName
}

function Stop-App {
    # Beendet nur Instanzen, die aus dem Installationsordner laufen.
    Get-Process -Name $App -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($InstallDir, [StringComparison]::OrdinalIgnoreCase) } |
        ForEach-Object {
            if ($PSCmdlet.ShouldProcess("$App (PID $($_.Id))", 'Beenden')) {
                $_ | Stop-Process -Force
                $_ | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
            }
        }
}

function Assert-SafeInstallDir {
    # Verhindert, dass ein falsch gesetzter Pfad einen fremden Ordner loescht.
    if (-not (Test-Path $InstallDir)) { return }
    $hasFiles = [bool](Get-ChildItem $InstallDir -Force -ErrorAction SilentlyContinue | Select-Object -First 1)
    if ($hasFiles -and -not (Test-Path (Join-Path $InstallDir $Exe))) {
        throw "Der Ordner '$InstallDir' enthaelt Dateien, aber kein $Exe. Aus Sicherheitsgruenden wird er nicht angefasst."
    }
}

function New-Shortcut([string]$Path) {
    if ($PSCmdlet.ShouldProcess($Path, 'Verknuepfung anlegen')) {
        $shell = New-Object -ComObject WScript.Shell
        $lnk = $shell.CreateShortcut($Path)
        $lnk.TargetPath = Join-Path $InstallDir $Exe
        $lnk.WorkingDirectory = $InstallDir
        $lnk.Description = $App
        $lnk.Save()
    }
}

function Remove-ShortcutIfOurs([string]$Path) {
    # Nur Verknuepfungen entfernen, die auf diese Installation zeigen.
    if (-not (Test-Path $Path)) { return }
    $target = (New-Object -ComObject WScript.Shell).CreateShortcut($Path).TargetPath
    if ($target -and $target.StartsWith($InstallDir, [StringComparison]::OrdinalIgnoreCase)) {
        if ($PSCmdlet.ShouldProcess($Path, 'Verknuepfung entfernen')) { Remove-Item $Path -Force }
    }
}

function Test-DesktopRuntime {
    $runtimes = & dotnet --list-runtimes 2>$null
    return [bool]($runtimes | Select-String 'Microsoft\.WindowsDesktop\.App 9\.')
}

# ---------------------------------------------------------------- Deinstallieren
if ($Uninstall) {
    Write-Host "Deinstalliere $App aus $InstallDir ..."
    Stop-App
    Remove-ShortcutIfOurs $StartMenuLnk
    Remove-ShortcutIfOurs $DesktopLnk
    Remove-ShortcutIfOurs $StartupLnk

    Assert-SafeInstallDir
    if (Test-Path $InstallDir) {
        if ($PSCmdlet.ShouldProcess($InstallDir, 'Programmordner loeschen')) { Remove-Item $InstallDir -Recurse -Force }
    }
    $data = Get-DataDir
    if ($RemoveData) {
        if (Test-Path $data) {
            if ($PSCmdlet.ShouldProcess($data, 'Datenordner loeschen')) { Remove-Item $data -Recurse -Force }
        }
    } else {
        Write-Host "Die Daten bleiben erhalten: $data  (zum Loeschen: -RemoveData)"
    }
    Write-Host 'Fertig.'
    return
}

# ---------------------------------------------------------------- Installieren
if (-not (Test-DesktopRuntime)) {
    throw '.NET-9-Desktop-Runtime nicht gefunden (dotnet --list-runtimes). Installation: https://dotnet.microsoft.com/download/dotnet/9.0 (".NET Desktop Runtime", x64).'
}

if ($NoBuild) {
    $source = Join-Path $Root 'publish'
    if (-not (Test-Path (Join-Path $source $Exe))) { throw "Kein $Exe unter '$source'. Zuerst bauen oder -NoBuild weglassen." }
} else {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -or -not (& dotnet --list-sdks 2>$null | Select-String '^9\.')) {
        throw '.NET-9-SDK nicht gefunden (zum Bauen noetig). Alternativ ein fertiges publish-Verzeichnis mit -NoBuild verwenden.'
    }
    $source = Join-Path ([IO.Path]::GetTempPath()) "$App-publish"
    if (Test-Path $source) { Remove-Item $source -Recurse -Force }
    Write-Host "Baue $App ..."
    & dotnet publish (Join-Path $Root $Project) -c Release -o $source --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish ist fehlgeschlagen (Exit $LASTEXITCODE)." }
}

Assert-SafeInstallDir
Stop-App

if ($PSCmdlet.ShouldProcess($InstallDir, "Programmdateien kopieren (aus $source)")) {
    if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    Copy-Item (Join-Path $source '*') $InstallDir -Recurse -Force
}

if (-not $NoStartMenu)  { New-Shortcut $StartMenuLnk }
if ($DesktopShortcut)   { New-Shortcut $DesktopLnk }
if ($Autostart) { New-Shortcut $StartupLnk }   # Verknuepfung im Autostart-Ordner

Write-Host "$App installiert nach $InstallDir"
Write-Host "Daten: $(Get-DataDir)"
if ($Start) {
    if ($PSCmdlet.ShouldProcess((Join-Path $InstallDir $Exe), 'Starten')) { Start-Process (Join-Path $InstallDir $Exe) }
}
