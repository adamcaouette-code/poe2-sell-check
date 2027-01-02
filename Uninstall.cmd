@echo off
rem Removes PoE2 Sell Check for this Windows user. The lines under #PS are PowerShell.
rem One line on purpose: nothing more is read from this file once it has run.
set "SELF=%~f0"
powershell -NoProfile -ExecutionPolicy Bypass -Command "iex ((Get-Content -Raw -LiteralPath $env:SELF) -replace '(?s)^.*?#PS\r?\n')" & pause & exit /b
#PS
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:LOCALAPPDATA 'PoE2SellCheck'
$exe = Join-Path $dir 'PoE2SellCheck.exe'
# What a reinstall would want back. History, logs and saved price lists are not kept.
$keep = '^(settings|characters|builds|gear(-\d+)?)\.txt$'
$links = @(
    (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'PoE2 Sell Check.lnk'),
    (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'PoE2 Sell Check.url'),
    (Join-Path ([Environment]::GetFolderPath('Startup')) 'PoE2 Sell Check.lnk')
) | Where-Object { Test-Path -LiteralPath $_ }
function Get-App { Get-Process PoE2SellCheck -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } }

if (!(Test-Path -LiteralPath $dir) -and !$links) { 'PoE2 Sell Check is not installed for this user.'; return }
if ((Read-Host "Remove PoE2 Sell Check from $dir? (y/n)") -notmatch '^y') { 'Nothing was changed.'; return }

$saved = @(Get-ChildItem -LiteralPath $dir -File -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -match $keep })
$keeping = $false
if ($saved) {
    $bytes = ($saved | Measure-Object Length -Sum).Sum
    $size = if ($bytes -lt 1MB) { '{0:N0} KB' -f [Math]::Ceiling($bytes / 1KB) } else { '{0:N1} MB' -f ($bytes / 1MB) }
    # Anything but a clear "n" keeps them: the safe answer is the default.
    $keeping = (Read-Host "Keep your settings, characters, builds and saved gear ($size) in case you reinstall? (y/n)") -notmatch '^n'
}

if (Get-App) {
    # Ask the app to close itself first, the way its own updater does.
    try { $quit = [Threading.EventWaitHandle]::OpenExisting('PoE2SellCheck.Quit'); $null = $quit.Set(); $quit.Close() } catch {}
    for ($i = 0; $i -lt 10 -and (Get-App); $i++) { Start-Sleep -Milliseconds 300 }
    # The app restarts a copy that was killed, so keep going until none is left.
    for ($i = 0; $i -lt 10 -and (Get-App); $i++) { Get-App | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 300 }
    if (Get-App) { 'The app is still running. Right-click the raven near the clock, choose Exit, then run this again.'; return }
}

$links | ForEach-Object { Remove-Item -LiteralPath $_ -Force }
# The entry in Windows' list of installed apps.
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PoE2SellCheck' -Recurse -Force -ErrorAction SilentlyContinue
if (Test-Path -LiteralPath $dir) {
    if ($keeping) {
        Get-ChildItem -LiteralPath $dir -Force | Where-Object { $_.PSIsContainer -or $_.Name -notmatch $keep } | Remove-Item -Recurse -Force
        "Removed. Your settings are still in $dir"
    } else {
        Remove-Item -LiteralPath $dir -Recurse -Force
        'Removed, with your settings.'
    }
} else { 'Removed.' }
