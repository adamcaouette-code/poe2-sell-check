# Optional offline exporter for Windows PowerShell 5.1. Uses GDI+ only.
# All paths are relative to this script. Only writes to baked/ and manifest.json.
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot 'Render-Halos.ps1')
$outDir = Join-Path $PSScriptRoot 'baked'
[void][IO.Directory]::CreateDirectory($outDir)
$atlas = [Drawing.Bitmap]::FromFile((Join-Path $PSScriptRoot 'masters/crests.png'))
$body = [Drawing.Bitmap]::FromFile((Join-Path $PSScriptRoot 'masters/panel-button.png'))
$rows = @()
function Export-CardSprite($src, $key, $label, $srcBox, $wide, $high, $inset) {
  foreach ($tag in 100,125,150,200) {
    $k = $tag/100.0
    $w = [int][math]::Round($wide*$k)
    $h = [int][math]::Round($high*$k)
    $margin = [int][math]::Round($inset*$k)
    $file = "${key}_${tag}.png"
    $png = [Drawing.Bitmap]::new($w,$h,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($png)
    try {
      $g.Clear([Drawing.Color]::Transparent)
      $g.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
      $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
      $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
      $target = [Drawing.Rectangle]::new($margin,0,($w-2*$margin),$h)
      $source = [Drawing.Rectangle]::new($srcBox[0],$srcBox[1],$srcBox[2],$srcBox[3])
      $g.DrawImage($src,$target,$source,[Drawing.GraphicsUnit]::Pixel)
      $g.Flush()
      $dest = Join-Path $outDir $file
      $png.Save($dest,[Drawing.Imaging.ImageFormat]::Png)
      [ordered]@{key=$key; subject=$label; filename=$file; scale=$tag; width=$w; height=$h; source_xywh=$srcBox; sha256=(Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash.ToLowerInvariant()}
    } finally { $g.Dispose(); $png.Dispose() }
  }
}
try {
  if ($atlas.Width -ne 1536 -or $atlas.Height -ne 1024 -or $body.Width -ne 1254 -or $body.Height -ne 1254) { throw 'Unexpected atlas dimensions' }
  $labels = @('Normal / Wolf','Magic / Serpent','Rare / Raven','Unique / Dragon','Gem / Phoenix','Currency / Crowned skull')
  $atlasData=Get-CrestPixels $atlas
  for ($j=0;$j -lt 6;$j++) {
    $rows += Export-RoundCrest $atlasData $j "goth$j" $labels[$j] 'crests' $outDir
  }
  $rows += Export-CardSprite $body 'gothpanel' 'Card body' @(34,76,1186,872) 266 196 0
  $rows += Export-CardSprite $body 'gothload' 'Load listings' @(54,1010,1146,158) 248 34 0
  $rows | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Encoding Ascii
  Write-Host "Wrote $($rows.Count) PNGs in $outDir"
} finally { $atlas.Dispose(); $body.Dispose() }


