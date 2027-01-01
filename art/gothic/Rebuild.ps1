# Offline. Staging intermediates remain under gothic and are never packed.
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
& "$root/Base/Bake-Cards.ps1"
& "$root/Bake-Items.ps1"
& "$root/Verify-Halos.ps1"
[void][IO.Directory]::CreateDirectory("$root/../baked")
foreach($folder in 'Base/baked','baked'){
 foreach($file in (Get-ChildItem -LiteralPath "$root/$folder" -Filter '*.png')){
  $outName=$file.Name -replace '^goth([0-5])_', 'head$1_'
  Copy-Item -LiteralPath $file.FullName -Destination "$root/../baked/$outName" -Force
 }
}
& "$root/Bake-Windows.ps1"

