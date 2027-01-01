# Offline Windows build. Source sheets and output paths are local to this package.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$d=$PSScriptRoot
$dest=Join-Path $d '../baked'
$icons=Join-Path $d '../icons'
foreach($dir in $dest,$icons){[void][IO.Directory]::CreateDirectory($dir)}
function Open-Art($path){[Drawing.Bitmap]::FromFile((Resolve-Path $path).Path)}
$banners=Open-Art "$d/masters/friezes.png"
$coins=Open-Art "$d/masters/emblems.png"
$panel=Open-Art "$d/Base/masters/panel-button.png"
function New-Surface($w,$h) {
 $script:canvas=[Drawing.Bitmap]::new([int]$w,[int]$h,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $script:g=[Drawing.Graphics]::FromImage($canvas)
 $g.Clear([Drawing.Color]::Transparent)
 $g.InterpolationMode='HighQualityBicubic'
 $g.PixelOffsetMode='Half'
 $g.SmoothingMode='AntiAlias'
}
function Paint-Region($pic,$x,$y,$w,$h,$a,$b,$c,$e) {
 $g.DrawImage($pic,[Drawing.Rectangle]::new([int]$x,[int]$y,[int]$w,[int]$h),[Drawing.Rectangle]::new($a,$b,$c,$e),[Drawing.GraphicsUnit]::Pixel)
}
function Paint-Coin($idx,$x,$y,$sz) {
 $a=@(256,763,1275,254,763,1274)[$idx]
 $b=@(245,244,244,755,755,755)[$idx]
 $r=@(207,209,209,209,209,210)[$idx]
 $imgPath=[Drawing.Drawing2D.GraphicsPath]::new()
 $imgPath.AddEllipse([single]$x,[single]$y,[single]$sz,[single]$sz)
 $g.SetClip($imgPath)
 Paint-Region $coins $x $y $sz $sz ($a-$r) ($b-$r) (2*$r) (2*$r)
 $g.ResetClip()
 $w=[math]::Max(1.0,$sz*0.022)
 $pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#CBA870'),[single]$w)
 $g.DrawEllipse($pen,[single]($x+$w/2),[single]($y+$w/2),[single]($sz-$w),[single]($sz-$w))
 $pen.Dispose()
 $imgPath.Dispose()
}
function Save-Surface($path) {
 $g.Dispose()
 $canvas.Save($path,[Drawing.Imaging.ImageFormat]::Png)
 $canvas.Dispose()
}
function Save-Sprite($name) { Save-Surface (Join-Path $dest ($name+'_'+$tag+'.png')) }
foreach($tag in 100,125,150,200){
 $k=$tag/100.0
 foreach($j in 0..3){
  $key=@('lookupbar','historybar','settingsbar','upgradebar')[$j]
  $width=if($j -eq 0){620}else{276}
  $height=if($j -eq 0){102}else{46}
  New-Surface ($width*$k) ($height*$k)
  Paint-Region $banners 0 0 $canvas.Width $canvas.Height 0 ($j*256) 1536 256
  Save-Sprite $key
 }
 foreach($i in 0..5){
  $size=@(22,32,32,32,32,32)[$i]
  $n=[int]($k*$size)
  New-Surface $n $n
  Paint-Coin $i 0 0 $n
  Save-Sprite @('lens','raven','balance','hourglass','mechanism','anvil')[$i]
 }
 # Neutral card. Retain the approved stone frame and replace the central disc.
 $head=Open-Art "$dest/head0_$tag.png"
 New-Surface $head.Width $head.Height
 $g.DrawImageUnscaled($head,0,0)
 $head.Dispose()
 $dia=[int](68*$k)
 Paint-Coin 2 ([int](($canvas.Width-$dia)/2)) ([int]$k) $dia
 Save-Sprite 'head6'
 # Match the old API for clean upgrades and for any secondary frames.
 foreach($j in 0..2) {
  $width=@(250,600,250)[$j]
  New-Surface ($width*$k) (46*$k)
  Paint-Region $banners 0 0 $canvas.Width $canvas.Height 620 256 294 256
  if ($j -eq 0){Paint-Region $banners 0 0 (138*$k) $canvas.Height 0 256 768 256}
  if ($j -eq 2){Paint-Region $banners ($canvas.Width-[int](138*$k)) 0 (138*$k) $canvas.Height 768 256 768 256}
  Save-Sprite @('barl','barm','barr')[$j]
 }
 # Text-safe button halves with an empty central overlap, even for short controls.
 foreach($j in 0..1) {
  New-Surface (200*$k) (36*$k)
  $left=[int](12*$k)
  $w=$canvas.Width
  $h=$canvas.Height
  Paint-Region $panel 0 0 $w $h 310 215 640 144
  foreach($i in 0..1) {
   $line=[int](3*$k)
   $dy=if($i -eq 0){0}else{$h-$line}
   $sy=if($i -eq 0){80}else{926}
   Paint-Region $panel 0 $dy $w $line 440 $sy 350 15
  }
  $dx=if($j -eq 0){0}else{$w-$left}
  $sx=if($j -eq 0){34}else{1164}
  Paint-Region $panel $dx 0 $left $left $sx 77 55 57
  Paint-Region $panel $dx ($h-$left) $left $left $sx 891 55 57
  Paint-Region $panel $dx $left $left ($h-$left*2) $sx 400 55 160
  Save-Sprite @('btnl','btnr')[$j]
 }
 $length=[int](150*$k)
 $thick=[int](5*$k)
 New-Surface $length $thick
 Paint-Region $panel 0 0 $length $thick 365 78 517 24
 $g.Dispose();$canvas.Save("$dest/railh_$tag.png",[Drawing.Imaging.ImageFormat]::Png)
 $canvas.RotateFlip([Drawing.RotateFlipType]::Rotate90FlipNone)
 $canvas.Save("$dest/railv_$tag.png",[Drawing.Imaging.ImageFormat]::Png)
 $canvas.Dispose()
}
# Modern Windows ICO with PNG payloads.
$sizes=@(16,20,24,32,40,48,64,128,256)
$blobs=@()
foreach($s in $sizes){
 New-Surface $s $s
 Paint-Coin 1 0 0 $s
 $path=Join-Path $icons "Raven-$s.png"
 Save-Surface $path
 $blobs+=,([IO.File]::ReadAllBytes($path))
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $icons 'SellCheck.ico')))
try {
 $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
 $offset=6+16*$sizes.Count
 for($j=0;$j -lt $sizes.Count;$j++){
  $u=[byte]($sizes[$j]%256)
  $writer.Write($u);$writer.Write($u);$writer.Write([uint16]0)
  $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([int]$blobs[$j].Length);$writer.Write([int]$offset)
  $offset+=$blobs[$j].Length
 }
 foreach($b in $blobs){$writer.Write([byte[]]$b)}
}finally{$writer.Dispose()}
$panel.Dispose();$coins.Dispose();$banners.Dispose()
# Windows group icon references individual RT_ICON resources by ordinal.
$grp=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $icons 'Raven.grp')))
try {
 $grp.Write([uint16]0);$grp.Write([uint16]1);$grp.Write([uint16]$sizes.Count)
 for($j=0;$j -lt $sizes.Count;$j++){
  $u=[byte]($sizes[$j]%256)
  $grp.Write($u);$grp.Write($u);$grp.Write([uint16]0)
  $grp.Write([uint16]1);$grp.Write([uint16]32);$grp.Write([uint32]$blobs[$j].Length);$grp.Write([uint16]($j+1))
 }
}finally{$grp.Dispose()}
