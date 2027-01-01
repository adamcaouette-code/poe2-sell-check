# Windows PowerShell 5.1 or PowerShell 7. Never launch the installer during a build.
[CmdletBinding()]
param([switch]$TestOnly, [string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
if ($OutputDirectory) {
    $OutputDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
}
$project = Split-Path -Parent $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) ("PoE2SellCheck-build-" + [guid]::NewGuid().ToString('N'))
$package = Join-Path $work 'blood'
$originalPath = $env:PATH
$originalDb = $env:BLOOD_DB

function Invoke-BloodBuildStep {
    param([string[]]$Arguments)
    & $compiler @Arguments --frozen
    if ($LASTEXITCODE -ne 0) { throw "blood $Arguments failed (exit $LASTEXITCODE)" }
}

function Test-GoldenRows {
    # A separate entry point can only print fixtures. Never dispatch through sellcheck.main.
    $bridge = @'
namespace sellcheck

pub fn check_samples() needs { std.sys.Stdio, std.sys.Fs, std.sys.Env } fails { std.sys.IoError, std.Malformed, regex.Refused } {
    golden(std.os.args()[0])?
}
'@
    [IO.File]::WriteAllText((Join-Path $package 'fixture_bridge.blood'), $bridge)
    $driver = @'
namespace sellcheck.samples

pub fn main() needs { std.sys.Stdio, std.sys.Fs, std.sys.Env } fails { std.sys.IoError, std.Malformed, regex.Refused } {
    sellcheck.check_samples()?
}
'@
    [IO.File]::WriteAllText((Join-Path $package 'check_samples.blood'), $driver)
    $runner = Join-Path $work 'check_samples.exe'
    Invoke-BloodBuildStep -Arguments @('build', 'sellcheck.samples.main', '--dev', '-o', $runner)

    # PowerShell 5.1 would otherwise decode redirected UTF-8 using the console code page.
    $start = New-Object System.Diagnostics.ProcessStartInfo
    $start.FileName = $runner
    $start.Arguments = '"' + $project + '"'
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.StandardOutputEncoding = [Text.UTF8Encoding]::new($false, $true)
    $process = [Diagnostics.Process]::Start($start)
    try {
        $expected = [IO.File]::ReadAllLines((Join-Path $project 'tests\golden.tsv'))
        $i = 0
        $bad = 0
        while ($null -ne ($line = $process.StandardOutput.ReadLine())) {
            if ($i -ge $expected.Length -or
                ![string]::Equals([Uri]::UnescapeDataString($expected[$i]), [Uri]::UnescapeDataString($line), [StringComparison]::Ordinal)) {
                Write-Warning "Golden mismatch on row $($i + 1) ($($line.Split([char]9)[0]))"
                $bad++
            }
            $i++
        }
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "Fixture runner failed (exit $($process.ExitCode))" }
        if (!$i -or $i -ne $expected.Length -or $bad) {
            throw "Golden check failed. Expected $($expected.Length) rows, got $i with $bad mismatches."
        }
        Write-Host "Golden check passed ($i rows)."
    } finally {
        $process.Dispose()
    }
}

try {
    $env:BLOOD_DB = Join-Path $work 'db'
    $env:PATH = "$originalPath;$env:LOCALAPPDATA\Programs\Blood\bin;$env:ProgramFiles\LLVM\bin"
    $compiler = (Get-Command blood.exe -CommandType Application -ErrorAction Stop).Source
    $null = Get-Command clang.exe -CommandType Application -ErrorAction Stop
    foreach ($inputPath in 'tests\items', 'tests\prices', 'tests\golden.tsv', 'data') {
        if (!(Test-Path -LiteralPath (Join-Path $project $inputPath))) { throw "Missing build input $inputPath" }
    }
    # A wording that says the opposite of its label is the harmless side of that mod: ticking it mustn't warn.
    $opposite = @{ increased = 'reduced'; reduced = 'increased'; more = 'less'; less = 'more' }
    foreach ($row in [IO.File]::ReadAllLines((Join-Path $project 'data\waystone.txt'))) {
        $cells = $row.Split([char]9)
        foreach ($word in $opposite.Keys) {
            if ($cells[1] -cmatch "\b$word\b" -and @($cells | Select-Object -Skip 2) -cmatch "\b$($opposite[$word])\b") {
                throw "data\waystone.txt: '$($cells[1])' also matches its opposite"
            }
        }
    }
    $null = New-Item -ItemType Directory -Path $package
    Write-Host "Build directory $work"
    Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.blood' -File | Copy-Item -Destination $package
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'package.lock') -Destination $package

    Push-Location -LiteralPath $package
    try {
        Invoke-BloodBuildStep -Arguments @('check')
        Invoke-BloodBuildStep -Arguments @('test')
        Test-GoldenRows
        if ($TestOnly) { return }

        $packer = Join-Path $work 'pack.exe'
        $release = Join-Path $work 'unpacked.exe'
        $stage = Join-Path $work 'packing.exe'
        Invoke-BloodBuildStep -Arguments @('build', 'sellcheck.main', '--release', '-o', $release)
        Invoke-BloodBuildStep -Arguments @('build', 'sellcheck.pack.main', '--dev', '-o', $packer)
        [IO.File]::Copy($release, $stage)
        & $packer $stage $project
        if ($LASTEXITCODE -ne 0) { throw "Packing failed (exit $LASTEXITCODE)" }

        $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($stage)
        if ($version.OriginalFilename -cne 'PoE2SellCheck.exe' -or !$version.FileVersion) {
            throw 'Packed file is missing its installer version information.'
        }
        $outputFile = Join-Path $work 'PoE2SellCheck.exe'
        [IO.File]::Move($stage, $outputFile)
        if ($OutputDirectory) {
            $null = [IO.Directory]::CreateDirectory($OutputDirectory)
            $destination = Join-Path $OutputDirectory 'PoE2SellCheck.exe'
            [IO.File]::Copy($outputFile, $destination, $false)
            $outputFile = $destination
        }
        Write-Host "Built $outputFile (version $($version.FileVersion))"
    } finally {
        Pop-Location
    }
} finally {
    $env:BLOOD_DB = $originalDb
    $env:PATH = $originalPath
}
