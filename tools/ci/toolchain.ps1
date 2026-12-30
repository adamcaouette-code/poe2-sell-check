# Install only into the runner's temporary directory.
$ErrorActionPreference = 'Stop'

function Get-VerifiedArchive([string]$Url, [string]$Sha256) {
    $file = Join-Path $env:RUNNER_TEMP ([IO.Path]::GetFileName($Url))
    Invoke-WebRequest -Uri $Url -OutFile $file -MaximumRetryCount 3
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $Sha256) {
        throw "SHA-256 mismatch for $Url"
    }
    return $file
}

$blood = Join-Path $env:RUNNER_TEMP 'blood-0.0.27'
$zip = Get-VerifiedArchive 'https://github.com/anomalyco/blood/releases/download/v0.0.27/blood-0.0.27-windows-x86_64.zip' '38552892462cdf22eb3e1cf50a91ad9946105e298c2b87b2864ae0acc6eb0051'
Expand-Archive -LiteralPath $zip -DestinationPath $blood

# LLVM's x64 installer hash from Microsoft's LLVM.LLVM 21.1.8 winget manifest.
$llvm = Join-Path $env:RUNNER_TEMP 'llvm-21.1.8'
$installer = Get-VerifiedArchive 'https://github.com/llvm/llvm-project/releases/download/llvmorg-21.1.8/LLVM-21.1.8-win64.exe' '7a5386c26497db1691f320121e5b113364dd0274b98e55f15f4dbc00c0450113'
& 7z.exe x $installer "-o$llvm" -y -bso0
if ($LASTEXITCODE -ne 0) { throw 'LLVM extraction failed' }

$env:PATH = "$llvm\bin;$blood\bin;$env:PATH"
$env:BLOOD_CC = "$llvm\bin\clang.exe"
if ((& "$blood\bin\blood.exe" --version) -notmatch '^blood 0\.0\.27\b') { throw 'Wrong Blood version' }
if ((& $env:BLOOD_CC --version | Select-Object -First 1) -notmatch '^clang version 21\.1\.8\b') { throw 'Wrong Clang version' }
if ((& "$llvm\bin\lld-link.exe" --version) -notmatch 'LLD 21\.1\.8\b') { throw 'Wrong LLD version' }

"$blood\bin" >> $env:GITHUB_PATH
"$llvm\bin" >> $env:GITHUB_PATH
"BLOOD_CC=$env:BLOOD_CC" >> $env:GITHUB_ENV
"BLOOD_HOME_CI=$blood" >> $env:GITHUB_ENV
