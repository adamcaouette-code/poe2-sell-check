# Optional GDI+ layout reference. Requires the three bundled typefaces from the repository.
# Run from the repository root or pass -RepoRoot. Overwrites only the manual lookup proof.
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
$s=2
$ox=0
$oy=0
$out=[Drawing.Bitmap]::new(1240,920)
$g=[Drawing.Graphics]::FromImage($out)
$g.Clear([Drawing.ColorTranslator]::FromHtml('#101113'))
$g.TextRenderingHint='AntiAliasGridFit'
function stamp($key,$x,$y){
 $pic=[Drawing.Bitmap]::FromFile((Resolve-Path "$d/../baked/$($key)_200.png").Path)
 $g.DrawImageUnscaled($pic,[int]($x*$s),[int]($y*$s))
 $pic.Dispose()
}
function rect($x,$y,$w,$h,$color){
 $b=ink $color
 $g.FillRectangle($b,[single]($x*$s),[single]($y*$s),[single]($w*$s),[single]($h*$s))
 $b.Dispose()
}
foreach($y in 102,252,402){stamp railv 0 $y;stamp railv 615 $y}
foreach($x in 0,150,300,450,600){stamp railh $x 455}
stamp lookupbar 0 0
$gold='#F1D598'
$bronze='#B6975D'
$rule='#584B38'
$light='#f0e6d3'
$gray='#b9b0a1'
label 'Price lookup' 28 310 50 $gold Center 'Alegreya SC' 223
rect 238 74 65 .5 $bronze
rect 317 74 65 .5 $bronze
foreach($i in 0..5){rect (310-$i/2) (71.5+$i/2) ($i+.5) .5 $gold;rect (310-$i/2) (76.5-$i/2) ($i+.5) .5 $gold}
rect 588 11 24 24 $bronze
rect 588.5 11.5 23 23 '#281413'
$pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#d6b576'),3.4)
$g.SmoothingMode='AntiAlias'
$g.DrawLine($pen,1191,37,1209,55)
$g.DrawLine($pen,1191,55,1209,37)
$pen.Dispose()
stamp lens 19 116
rect 46 110 560 34 $bronze
rect 46.5 110.5 559 33 '#191a1d'
label 'rings, charms, runes' 15 55 126.5 $light
rect 14 152 592 270 $rule
rect 14.5 152.5 591 269 '#101113'
rect 14.5 152.5 591 26 '#242224'
rect 14.5 178.5 591 .5 $rule
rect 281 159 .5 13 $rule
rect 467 159 .5 13 $rule
label 'Item' 14 21 165 '#d6b576' Near 'Barlow SemiBold'
label 'Type' 14 288 165 '#d6b576' Near 'Barlow SemiBold'
label 'Price' 14 474 165 $gold Near 'Barlow SemiBold'
foreach($j in 0..7){rect (510+$j/2) (164+$j/2) (8-$j) .5 $gold}
# Fictional prices for layout only.
$rows=@(
 @('Kalandra''s Touch','Ring','42 divine'),
 @('Dream Fragments','Sapphire Ring','18 divine'),
 @('Ingenuity of the Watcher','Golden Charm','7 divine'),
 @('Thief''s Torment','Emerald Ring','3 divine'),
 @('Death Rush','Amethyst Ring','85 chaos'),
 @('Polcirkeln','Sapphire Ring, corrupted','52 chaos'),
 @('Blackflame','Amethyst Ring','39 chaos, 8h old'),
 @('Greater Storm Rune','Runes','20 exalted'),
 @('Greater Iron Rune','Runes','14 exalted'),
 @('Greater Frost Rune','Runes','9 exalted'),
 @('Lesser Body Rune','Runes','2 exalted'))
for($i=0;$i -lt $rows.Count;$i++){
 $top=179+$i*22
 if($i%2){rect 14.5 $top 581 22 '#17181b'}
 if($i -eq 2){rect 14.5 $top 581 22 '#403327'}
 $c=if($i -lt 7){'#D69058'}else{$light}
 label $rows[$i][0] 15 21 ($top+11) $c
 label $rows[$i][1] 15 288 ($top+11) $gray Near 'Barlow' 172
 label $rows[$i][2] 15 474 ($top+11) $gold Near 'Barlow' 118
}
rect 596 179 9 242 '#191a1d'
rect 599 179 3 72 '#776344'
label 'Search by name or type. Separate searches with commas.' 15 16 439 $gray Near 'Barlow' 570
$target=[IO.Path]::GetFullPath("$d/../../previews")
[void][IO.Directory]::CreateDirectory($target)
$g.Dispose()
$out.Save("$target/Price-Lookup.png",[Drawing.Imaging.ImageFormat]::Png)
$out.Dispose()
$fc.Dispose()
