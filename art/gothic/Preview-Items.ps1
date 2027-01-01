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
  sprite $index 0 0 0 108
  label $title 20 156 89 $tone Center 'Alegreya SC' 212
  label $act 26 47 ($y+25) $col Near 'Alegreya SC' 111
  label $price 20 265 ($y+25) '#f3e7ce' Far 'Barlow SemiBold' 106
  rule ($y+43)
  label $why 14 48 ($y+58) '#e2d7c6' Near 'Barlow' 215
}
$labels=@('Waystone','Charm','Life Flask','Mana Flask','Jewel','Relic','Tablet','Trial Key','Rune','Essence','Soul Core','Fragment')
$keys=@('gothwaystone','gothcharm','gothlifeflask','gothmanaflask','gothjewel','gothrelic','gothtablet','gothtrialkey','gothrune','gothessence','gothsoulcore','gothfragment')
foreach($tag in 100,200) {
 $s=$tag/100
 $out=[Drawing.Bitmap]::new((960*$s),(738*$s))
 $g=[Drawing.Graphics]::FromImage($out)
 $g.Clear([Drawing.ColorTranslator]::FromHtml('#1b1e22'))
 $g.TextRenderingHint='AntiAliasGridFit'
 $art=@{}
 Get-ChildItem "$d/baked/*_$tag.png","$d/Base/baked/gothpanel_$tag.png" | ForEach-Object {$art[$_.BaseName.Split('_')[0]]=[Drawing.Bitmap]::FromFile($_.FullName)}
 card 12 12 'gothwaystone' 'Waystone (Tier 8)' '#dfdcd8' 'Run it' '#c5b7a2' 'Tier 8' 'Too low to sell for much'
 card 324 12 'gothcharm' 'Golden Charm' '#a4acff' 'Keep' '#d8b982' '' 'More charges on your current charm'
 card 636 12 'gothwaystone' 'Waystone (Tier 15)' '#f2d379' 'Check' '#edb65a' 'Tier 15' 'Press again to see listings'
 $pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#75634b'),$s)
 $g.DrawLine($pen,(33*$s),(218*$s),(927*$s),(218*$s))
 $pen.Dispose()
 for($j=0;$j -lt 12;$j++) {
   $ox=12+($j%3)*312
   $oy=232+[math]::Floor($j/3)*126
   sprite $keys[$j] 0 0 0 108
   label $labels[$j] 19 156 89 '#ebd5aa' Center 'Alegreya SC' 212
 }
 $out.Save("$d/Item-Preview-$tag.png",[Drawing.Imaging.ImageFormat]::Png)
 $g.Dispose();$out.Dispose()
 foreach($p in $art.Values){$p.Dispose()}
}
$fc.Dispose()

