# This exercises the real per-user installer. Run only on a disposable GitHub-hosted Windows runner.
[CmdletBinding()]
param([string]$BloodExe, [string]$LegacyExe)

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -cne 'true' -or $env:INSTALL_RUNNER -cne 'github-hosted' -or $env:RUNNER_OS -cne 'Windows') {
    throw 'Install tests require a GitHub-hosted Windows Actions runner.'
}
$BloodExe = (Get-Item -LiteralPath $BloodExe).FullName
$LegacyExe = (Get-Item -LiteralPath $LegacyExe).FullName
$dir = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'PoE2SellCheck'
$installed = Join-Path $dir 'PoE2SellCheck.exe'
$settings = Join-Path $dir 'settings.txt'
$quitName = 'PoE2SellCheck.Quit'

function Get-CheckProcesses {
    Get-CimInstance Win32_Process -Filter "Name = 'PoE2SellCheck.exe'"
}

function Test-QuitReady {
    $event = $null
    if (![Threading.EventWaitHandle]::TryOpenExisting($quitName, [ref]$event)) { return $false }
    $event.Dispose()
    return $true
}

function Wait-CheckState([string]$Description, [scriptblock]$Condition) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $state = & $Condition
        if ($state) { return $state }
        Start-Sleep -Milliseconds 300
    } while ($timer.Elapsed.TotalSeconds -lt 45)
    Get-CheckProcesses | Format-Table ProcessId, ParentProcessId, ExecutablePath, CommandLine | Out-Host
    throw "Timed out waiting for $Description"
}

function Assert-SameFile([string]$Path, [string]$ExpectedHash) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $ExpectedHash) {
        throw "Unexpected contents of $Path"
    }
}

function Start-Installer([string]$Path) {
    $installer = Start-Process -FilePath $Path -WindowStyle Hidden -PassThru
    try {
        if (!$installer.WaitForExit(45000)) { throw "Installer timed out for $Path" }
        if ($installer.ExitCode -ne 0) { throw "Installer exited with $($installer.ExitCode)" }
    } finally {
        $installer.Dispose()
    }
    Assert-SameFile $installed (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

function Wait-BloodApp([int]$PreviousChild = 0, [int]$OriginalParent = 0) {
    Wait-CheckState 'the installed Blood parent and a ready --run child' {
        $all = @(Get-CheckProcesses)
        if ($all.Count -ne 2 -or @($all | Where-Object { $_.ExecutablePath -ne $installed }).Count) { return $false }
        $child = @($all | Where-Object { $_.CommandLine -match '(?:^|\s)--run(?:\s|$)' })
        if ($child.Count -ne 1 -or $child[0].ProcessId -eq $PreviousChild) { return $false }
        $parent = $all | Where-Object { $_.ProcessId -ne $child[0].ProcessId }
        if ($OriginalParent -and $parent.ProcessId -ne $OriginalParent) { return $false }
        if ($child[0].ParentProcessId -eq $parent.ProcessId -and (Test-QuitReady)) { return $child[0] }
    }
}

function Wait-LegacyApp {
    Wait-CheckState 'one installed C# process and its Quit event' {
        $all = @(Get-CheckProcesses)
        if ($all.Count -eq 1 -and $all[0].ExecutablePath -eq $installed -and
            $all[0].CommandLine -notmatch '(?:^|\s)--run(?:\s|$)' -and (Test-QuitReady)) { return $all[0] }
    }
}

function Stop-ThroughQuit {
    $event = [Threading.EventWaitHandle]::OpenExisting($quitName)
    try {
        if (!$event.Set()) { throw 'Could not signal Quit' }
    } finally {
        $event.Dispose()
    }
    $null = Wait-CheckState 'all processes and the Quit event to go away' {
        return !(Get-CheckProcesses) -and !(Test-QuitReady)
    }
    Start-Sleep -Seconds 2
    if (Get-CheckProcesses) { throw 'App restarted after a normal quit' }
}

if ((Test-Path -LiteralPath $dir) -or (Get-CheckProcesses) -or (Test-QuitReady)) {
    throw 'Expected a clean runner with no previous installation'
}

Write-Host 'Fresh Blood install'
Start-Installer $BloodExe
$null = Wait-BloodApp
$null = Wait-CheckState 'the Installed apps entry and its uninstaller' {
    $entry = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PoE2SellCheck' -ErrorAction SilentlyContinue
    return $entry -and $entry.UninstallString.Contains("$dir\Uninstall.cmd") -and (Test-Path -LiteralPath "$dir\Uninstall.cmd")
}
Stop-ThroughQuit

Write-Host 'Seed settings and start the legacy app'
[IO.File]::WriteAllLines($settings, [string[]]@('trigger=Key:F5', 'league=Standard', 'min=25', 'focus=Defence', 'textsize=1'))
$seed = (Get-FileHash -LiteralPath $settings).Hash
Start-Installer $LegacyExe
$legacy = Wait-LegacyApp
Assert-SameFile $settings $seed

Write-Host 'Upgrade the running C# copy to Blood'
Start-Installer $BloodExe
$child = Wait-BloodApp
if (Get-Process -Id $legacy.ProcessId -ErrorAction SilentlyContinue) { throw 'Old C# process is still running' }
Assert-SameFile $settings $seed

Write-Host 'Simulate a crash of only the installed --run child'
$victim = Get-Process -Id $child.ProcessId
if ($victim.Path -ne $installed) { throw 'Unexpected child path' }
Stop-Process -InputObject $victim -Force
$restarted = Wait-BloodApp $child.ProcessId $child.ParentProcessId
if ($restarted.CommandLine -notmatch '\s--restarted\s+\d+') { throw 'Missing crash restart flag and exit code' }
Assert-SameFile $settings $seed
Stop-ThroughQuit

Write-Host 'Roll back to the legacy C# build'
Start-Installer $LegacyExe
$null = Wait-LegacyApp
Assert-SameFile $settings $seed
Stop-ThroughQuit
Write-Host 'Install, upgrade, crash recovery, shutdown and rollback passed.'
