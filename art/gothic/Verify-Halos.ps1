# Check the actual exported pixels along the exposed arcs at each scale.
$ErrorActionPreference='Stop'
$d=$PSScriptRoot
Add-Type -AssemblyName System.Drawing
if (-not ('HaloRaster' -as [type])) { Add-Type -Path "$d/Base/HaloRaster.cs" }
$rows=@()
$guides=[HaloRaster].GetField('Guides',[Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
$id=-1
foreach ($part in @('/Base','')) {
  $manifest=Get-Content -Raw -LiteralPath "$d$part/manifest.json" | ConvertFrom-Json
  foreach ($e in $manifest){
    $file="$d$part/baked/"+$e.filename
    if ((Get-FileHash -LiteralPath $file).Hash -ne $e.sha256) {throw "Hash mismatch $file"}
    if (!$e.halo_center_px) {continue}
    if ($e.scale -eq 100){ $id++ }
    $guide=$guides[$id]
    $k=$e.scale/100.0
    $pic=[Drawing.Bitmap]::FromFile($file)
    try {
      if ($pic.Width -ne 312*$k -or $pic.Height -ne 108*$k -or $pic.GetPixel(0,0).A -ne 0) {throw "Wrong dimensions or missing alpha in $file"}
      $x=$e.halo_center_px[0]
      $y=$e.halo_center_px[1]
      $radius=$e.halo_radius_px
      $err=@()
      # Sample the strongest outward brightness drop across the rim and its
      # dark outline. Use pixel centers and measure distance back to the
      # declared center. Ignore intersections where foreground art covers it.
      for ($arc=4;$arc -lt $guide.Length;$arc+=2){
        for ($angle=$guide[$arc]+3; $angle -lt ($guide[$arc+1]-2);$angle+=4){
          $u=[math]::Sin($angle*[math]::PI/180)
          $v=-[math]::Cos($angle*[math]::PI/180)
          if (($y+($radius*$v)) -gt (68*$k)) {continue}
          $prev=0; $max=0
          $best=0
          for ($p=-3.5; $p -le 1.5; $p+=0.25){
            $xx=[int][math]::Floor($x+($radius+$p*$k)*$u)
            $yy=[int][math]::Floor($y+($radius+$p*$k)*$v)
            if ($yy -lt 0){continue}
            $c=$pic.GetPixel($xx,$yy)
            $light=$c.R*$c.A; $power=$prev-$light; $prev=$light
            if ($power -gt $max){
              $max=$power
              $best=[math]::Sqrt([math]::Pow($xx+0.5-$x,2)+[math]::Pow($yy+0.5-$y,2))
            }
          }
          if ($max -gt 4800){$err+=[math]::Abs(($best-$radius)/$k + 0.25 - 0.5/$k)}
        }
      }
      if ($err.Count -lt 8){throw "Insufficient sample points in $file"}
      $sorted=@($err | Sort-Object)
      $p90=$sorted[[int][math]::Floor(0.9*($err.Count-1))]
      if ($p90 -gt 1.0){ throw "Check highlighted rim in $file ($p90)" }
      $rows+=[pscustomobject]@{file=$e.filename;scale=$e.scale;diameter_px=[math]::Round(2*$radius,3);samples=$err.Count;edge_error_p90_logical_px=[math]::Round($p90,3)}
    } finally {$pic.Dispose()}
  }
}
if ($rows.Count -ne 72){throw 'Expected 72 header sprites'}
$rows | Export-Csv -NoTypeInformation -LiteralPath "$d/halo-checks.csv" -Encoding ASCII
$rows | Measure-Object -Property edge_error_p90_logical_px -Maximum



