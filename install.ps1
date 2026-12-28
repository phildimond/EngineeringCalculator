#Requires -Version 5.1
<#
.SYNOPSIS
    Installs EngineeringCalculator for the current user on Windows.
.DESCRIPTION
    Publishes a self-contained win-x64 release to
    %LOCALAPPDATA%\EngineeringCalculator and creates a Start Menu shortcut.
.PARAMETER Uninstall
    Removes the installation and Start Menu shortcut.
#>
param(
    [switch]$Uninstall
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$AppName    = 'EngineeringCalculator'
$RootDir    = $PSScriptRoot
$SrcCsproj  = Join-Path $RootDir "src\$AppName\$AppName.csproj"
$InstallDir = Join-Path $env:LOCALAPPDATA $AppName
$StartMenu  = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\$AppName.lnk"
$ExePath    = Join-Path $InstallDir "$AppName.exe"

if ($Uninstall) {
    Write-Host "Uninstalling $AppName ..."
    if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
    if (Test-Path $StartMenu)  { Remove-Item $StartMenu  -Force }
    Write-Host "$AppName uninstalled."
    exit 0
}

# Stop a running instance
$running = Get-Process -Name $AppName -ErrorAction SilentlyContinue
if ($running) {
    Write-Warning "$AppName is running (PID $($running.Id)). Close it first, then re-run this script."
    exit 1
}

Write-Host "Publishing $AppName to $InstallDir ..."
$env:DOTNET_CLI_TELEMETRY_OPTOUT              = '1'
$env:AVALONIA_TELEMETRY_OPTOUT                = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'

if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }

dotnet publish $SrcCsproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $InstallDir `
    --nologo -v quiet

if ($LASTEXITCODE -ne 0) {
    Write-Error "dotnet publish failed (exit $LASTEXITCODE)."
    exit $LASTEXITCODE
}

Write-Host "Creating Start Menu shortcut ..."
$wsh = New-Object -ComObject WScript.Shell
$lnk = $wsh.CreateShortcut($StartMenu)
$lnk.TargetPath       = $ExePath
$lnk.WorkingDirectory = $InstallDir
$lnk.Description      = 'A calculator for engineering work, with SI prefixes and scientific notation'
$lnk.IconLocation     = $ExePath
$lnk.Save()

Write-Host "Done. EngineeringCalculator installed to $InstallDir"
Write-Host "      Shortcut: $StartMenu"
