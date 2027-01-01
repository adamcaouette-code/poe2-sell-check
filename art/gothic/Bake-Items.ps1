# Optional offline exporter for Windows PowerShell 5.1. Uses GDI+ only.
# All paths are relative to this script. Only writes to baked/ and manifest.json.
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$outDir = Join-Path $PSScriptRoot 'baked'
[void][IO.Directory]::CreateDirectory($outDir)
$rows = @()
. (Join-Path $PSScriptRoot 'Base/Render-Halos.ps1')
$labels = @('Waystone','Charm','Life Flask','Mana Flask','Jewel','Relic','Tablet','Trial Key','Rune','Essence','Soul Core','Fragment')
$keys = @('gothwaystone','gothcharm','gothlifeflask','gothmanaflask','gothjewel','gothrelic','gothtablet','gothtrialkey','gothrune','gothessence','gothsoulcore','gothfragment')
$rows = @()
foreach($sheet in 'journey','endgame') {
  $atlas = [Drawing.Bitmap]::FromFile((Join-Path $PSScriptRoot "masters/$sheet.png"))
  try {
    if ($atlas.Width -ne 1536 -or $atlas.Height -ne 1024) { throw 'Unexpected atlas dimensions' }
    $atlasData=Get-CrestPixels $atlas
    for ($j=0;$j -lt 6;$j++) {
      $i=if ($sheet -eq 'journey') {$j} else {$j+6}
      $rows += Export-RoundCrest $atlasData ($i+6) $keys[$i] $labels[$i] $sheet $outDir
    }
  } finally { $atlas.Dispose() }
}
$rows | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Encoding Ascii
Write-Host "Wrote $($rows.Count) sprites."


