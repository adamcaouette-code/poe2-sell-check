# Package only the verified Windows binary and redistribution notices.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$BloodRoot,
    [Parameter(Mandatory)][string]$Out
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$source = [IO.File]::ReadAllText((Join-Path $root 'blood/net.blood'))
if ($source -cnotmatch '(?m)^pub const VERSION: str = "([0-9]+\.[0-9]+\.[0-9]+)"\s*$') {
    throw 'Could not read VERSION from blood/net.blood'
}
$version = $Matches[1]
if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -cne "v$version") {
    throw "Tag $env:GITHUB_REF_NAME does not match v$version"
}
$exePath = (Get-Item -LiteralPath $Exe).FullName
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($exePath)
if ($info.OriginalFilename -cne 'PoE2SellCheck.exe' -or $info.FileVersion -cne "$version.0") {
    throw "Expected a packed PoE2SellCheck.exe version $version.0"
}

# Check ASCII and UTF-16LE, including unaligned strings in the packed resources.
$byteText = [Text.Encoding]::GetEncoding(28591)
$binary = $byteText.GetString([IO.File]::ReadAllBytes($exePath))
foreach ($marker in 'SELLCHECK_TEST_API', '127.0.0.1', '--audit') {
    if ($binary.Contains($marker) -or $binary.Contains($byteText.GetString([Text.Encoding]::Unicode.GetBytes($marker)))) {
        throw "Release contains test marker $marker"
    }
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ("sellcheck-zip-" + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $stage
Copy-Item -LiteralPath $exePath -Destination "$stage/PoE2SellCheck.exe"
Copy-Item -LiteralPath "$root/LICENSE", "$root/licenses", "$root/Install.cmd", "$root/Uninstall.cmd" -Destination $stage -Recurse
# Both locked packages (pkg/regex and pkg/zip) come from the same Blood release.
$notices = New-Item -ItemType Directory -Path "$stage/licenses/Blood"
foreach ($file in 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'UNICODE-LICENSE.txt') {
    Copy-Item -LiteralPath (Join-Path $BloodRoot $file) -Destination $notices.FullName
}
[IO.File]::WriteAllText("$notices/packages.txt", "Blood 0.0.27, pkg/regex and pkg/zip (MIT). See LICENSE and THIRD-PARTY-NOTICES.md in this folder. https://github.com/anomalyco/blood/tree/v0.0.27")

$null = [IO.Directory]::CreateDirectory($Out)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = Join-Path $Out 'PoE2SellCheck.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $archive)
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $Out 'SHA256SUMS.txt'), "$hash  PoE2SellCheck.zip" + [char]10)
Write-Host "$hash  PoE2SellCheck.zip"
Get-FileHash -LiteralPath $exePath -Algorithm SHA256
