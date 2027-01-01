# Optional GDI+ layout reference. Requires the three bundled typefaces from the repository.
# Run from the repository root or pass -RepoRoot. Overwrites only the two proof PNGs here.
param([string]$RepoRoot = (Get-Location).Path)
foreach ($fontName in 'AlegreyaSC_700Bold.ttf','Barlow_400Regular.ttf','Barlow_600SemiBold.ttf') {
 if (!(Test-Path -LiteralPath (Join-Path $RepoRoot "fonts/$fontName"))) { throw "Missing $fontName. Supply -RepoRoot with the checkout root." }
}
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$d=$PSScriptRoot
$fc=[Drawing.Text.PrivateFontCollection]::new()
Get-ChildItem "$RepoRoot/fonts/*.ttf" | ForEach-Object {$fc.AddFontFile($_.FullName)}
$families=@{}
foreach($fam in $fc.Families){ $families[$fam.Name]=$fam }
function ink($color) {return [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($color))}
function label($str,$px,$x,$y,$color,$align='Near',$kind='Barlow',$limit=235) {
  $fmt=[Drawing.StringFormat]::GenericTypographic.Clone()
  $fmt.Alignment=$align
  $fmt.LineAlignment='Center'
  $fmt.FormatFlags=$fmt.FormatFlags -bor [Drawing.StringFormatFlags]::NoWrap
  $style=if($kind -eq 'Alegreya SC'){'Bold'}else{'Regular'}
  do {
    $font=[Drawing.Font]::new($families[$kind],($px*$s),$style,[Drawing.GraphicsUnit]::Pixel)
    if ($g.MeasureString($str,$font,4096,$fmt).Width -le $limit*$s -or $px -le 10) {break}
    $font.Dispose()
    $px-=0.5
  }while($true)
  $br=ink $color
  $g.DrawString($str,$font,$br,[Drawing.PointF]::new((($ox+$x)*$s),(($oy+$y)*$s)),$fmt)
  $font.Dispose();$br.Dispose();$fmt.Dispose()
}
function sprite($key,$x,$y,$sy,$height) {
  $p=$art[$key]
  $dest=[Drawing.Rectangle]::new((($ox+$x)*$s),(($oy+$y)*$s),$p.Width,($height*$s))
  $rect=[Drawing.Rectangle]::new(0,($sy*$s),$p.Width,($height*$s))
  $g.DrawImage($p,$dest,$rect,[Drawing.GraphicsUnit]::Pixel)
}
function rule($y){
 $p=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#887450'),$s)
 $g.DrawLine($p,(($ox+49)*$s),(($oy+$y)*$s),(($ox+263)*$s),(($oy+$y)*$s))
 $p.Dispose()
}
function card($ox,$oy,$index,$title,$tone,$act,$col,$price,$why,$detail=$false){
  $y=104
  $h=80
  if($detail){$y+=16;$h=244}
  $a=[math]::Min(91,[int]($h/2));$b=[math]::Min(103,($h-$a))
  sprite 'gothpanel' 23 $y 0 $a
  for($i=$a;$i -lt ($h-$b);$i+=2){sprite 'gothpanel' 23 ($y+$i) 91 ([math]::Min(2,($h-$b-$i)))}
  sprite 'gothpanel' 23 ($y+$h-$b) (196-$b) $b
  $scrim=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(110,9,9,10))
  $g.FillRectangle($scrim,(($ox+28)*$s),(($oy+$y+3)*$s),(256*$s),(($h-8)*$s))
  $scrim.Dispose()
  if($detail){
    sprite "goth$index" 0 0 0 82
    for($i=0;$i -lt 16;$i+=2){sprite "goth$index" 0 (82+$i) 80 2}
    sprite "goth$index" 0 98 82 26
    label $title 19 156 88 $tone Center 'Alegreya SC' 212
    label 'Dunerunner Sandals' 13 156 105 '#cebda5' Center 'Barlow' 210
  }else{
    sprite "goth$index" 0 0 0 108
    label $title 20 156 89 $tone Center 'Alegreya SC' 212
  }
  label $act 26 47 ($y+25) $col Near 'Alegreya SC' 111
  label $price 22 265 ($y+25) '#f3e7ce' Far 'Barlow SemiBold' 106
  if(!$detail){
    rule ($y+43)
    label $why 14 48 ($y+58) '#e2d7c6' Near 'Barlow' 215
    return
  }
  label 'Estimates agree' 13 48 ($y+47) '#c9bca8'
  rule ($y+62)
  label 'StashSage (ask, not sold)' 13 48 ($y+78) '#e2d7c6'
  label '3 divine' 15 265 ($y+78) '#efe6d2' Far 'Barlow SemiBold'
  rule ($y+94)
  $mods=@('112 maximum life','30% movement speed','38% fire resistance','40% cold resistance')
  for($i=0;$i -lt 4;$i++){
    $cy=$y+111+$i*23
    label '+' 16 48 $cy '#a8ca7c' Near 'Barlow SemiBold'
    label @('T1','T2','T2','T2')[$i] 14 66 $cy '#e7c579' Near 'Barlow SemiBold'
    label $mods[$i] 14 96 $cy '#efe6d2'
  }
  sprite 'gothload' 32 ($y+199) 0 34
  label 'Click to load similar items' 15 156 ($y+216) '#211507' Center 'Alegreya SC' 207
}
foreach($tag in 100,200) {
 $s=$tag/100
 $out=[Drawing.Bitmap]::new((660*$s),(592*$s))
 $g=[Drawing.Graphics]::FromImage($out)
 $g.Clear([Drawing.ColorTranslator]::FromHtml('#22252a'))
 $g.TextRenderingHint='AntiAliasGridFit'
 $art=@{}
 Get-ChildItem "$d/baked/*_$tag.png" | ForEach-Object {$art[$_.BaseName.Split('_')[0]]=[Drawing.Bitmap]::FromFile($_.FullName)}
 card 10 10 2 'Dread Trail' '#f2d379' 'Sell' '#a7c976' '3 divine' 'T1 life, 30% movement speed'
 card 10 201 0 'Superior Colosseum Plate' '#dfdcd8' 'Salvage' '#eea861' '9 exalted' 'Gives 4 scraps. Not worth selling'
 card 338 18 2 'Dread Trail' '#f2d379' 'Sell' '#a7c976' '3 divine' '' $true
 $ox=0;$oy=396
 rule 5
 $ox=348;rule 5
 for($j=0;$j -lt 4;$j++) {
   $ox=([int]($j%2))*320+10
   $oy=414+[math]::Floor($j/2)*85
   $id=@(1,3,4,5)[$j]
   $key="goth$id"
   $p=$art[$key]
   $g.DrawImage($p,[Drawing.Rectangle]::new((($ox+45)*$s),($oy*$s),(222*$s),(77*$s)))
   label @('Magic','Unique','Gem','Currency')[$j] 14 156 64 @('#a4acff','#ee9a62','#7bcfb6','#e0c99c')[$j] Center 'Alegreya SC'
 }
 $out.Save("$d/Preview-$tag.png",[Drawing.Imaging.ImageFormat]::Png)
 $g.Dispose();$out.Dispose()
 foreach($p in $art.Values){$p.Dispose()}
}
$fc.Dispose()



