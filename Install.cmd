@echo off
rem Installs what PoE2 Sell Check needs, then the app. The lines under #PS are PowerShell.
set "SELF=%~f0"
powershell -NoProfile -ExecutionPolicy Bypass -Command "iex ((Get-Content -Raw -LiteralPath $env:SELF) -replace '(?s)^.*?#PS\r?\n')" & pause & exit /b
#PS
$ErrorActionPreference = 'Stop'
$exe = Join-Path (Split-Path -Parent $env:SELF) 'PoE2SellCheck.exe'
if (!(Test-Path -LiteralPath $exe)) { 'PoE2SellCheck.exe should be beside this file. Unzip the whole download first.'; return }

# The one thing the app needs that Windows may not have: Microsoft's Visual C++ 2015-2022 x64 runtime.
if (!(Test-Path -LiteralPath "$env:SystemRoot\System32\vcruntime140.dll")) {
    $url = 'https://aka.ms/vs/17/release/vc_redist.x64.exe'
    'The app needs the Microsoft Visual C++ runtime, which this PC does not have.'
    if ((Read-Host "Download it from Microsoft ($url) and install it? Windows will ask for permission. (y/n)") -notmatch '^y') {
        "Not installed. You can get it yourself from $url and run this again."; return
    }
    $redist = Join-Path $env:TEMP 'vc_redist.x64.exe'
    [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
    Invoke-WebRequest $url -OutFile $redist -UseBasicParsing
    # Run it only if Windows says Microsoft signed it.
    $sig = Get-AuthenticodeSignature -LiteralPath $redist
    if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
        Remove-Item -LiteralPath $redist -Force
        'The download was not signed by Microsoft, so it was deleted. Nothing was installed.'; return
    }
    $code = (Start-Process $redist -ArgumentList '/install', '/passive', '/norestart' -Wait -PassThru).ExitCode
    Remove-Item -LiteralPath $redist -Force
    # 3010: installed, wants a restart later. 1638: a newer one is already there.
    if ($code -notin 0, 3010, 1638) { "The runtime did not install (code $code). Nothing else was changed."; return }
}

# The app installs itself into %LOCALAPPDATA%\PoE2SellCheck, adds a desktop shortcut, lists itself under Installed apps and starts.
Start-Process $exe
'Installed. Look for the raven near the clock.'
