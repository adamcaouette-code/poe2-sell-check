# Offline sprite renderer shared by the two export scripts.
Add-Type -AssemblyName System.Drawing
if (-not ('HaloRaster' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'HaloRaster.cs') }
function Get-CrestPixels([Drawing.Bitmap]$Image) {
    $rect = [Drawing.Rectangle]::new(0,0,$Image.Width,$Image.Height)
    $lock = $Image.LockBits($rect,[Drawing.Imaging.ImageLockMode]::ReadOnly,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        if ($lock.Stride -ne 4*$Image.Width) { throw 'Nonstandard image stride' }
        $block = [byte[]]::new($lock.Stride*$lock.Height)
        [Runtime.InteropServices.Marshal]::Copy($lock.Scan0,$block,0,$block.Length)
        return ,$block
    } finally { $Image.UnlockBits($lock) }
}
$leaf=[Drawing.Bitmap]::FromFile((Join-Path $PSScriptRoot 'masters/leaf.png'))
try {
    $leafW=$leaf.Width
    $leafH=$leaf.Height
    $gold=Get-CrestPixels $leaf
} finally { $leaf.Dispose() }

function Export-RoundCrest($atlasData,$id,$key,$subject,$sheet,$outDir){
    $canvas=[Drawing.Bitmap]::new(1248,432,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $m=[HaloRaster]::Geometry($id)
    $block=[HaloRaster]::Bake($atlasData,1536,$gold,$leafW,$leafH,$id)
    $lock=$canvas.LockBits([Drawing.Rectangle]::new(0,0,1248,432),[Drawing.Imaging.ImageLockMode]::WriteOnly,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try { [Runtime.InteropServices.Marshal]::Copy($block,0,$lock.Scan0,$block.Length) }
    finally { $canvas.UnlockBits($lock) }
    try {
        foreach($tag in 100,125,150,200){
            $k=$tag/100.0
            $w=[int](312*$k)
            $h=[int](108*$k)
            $dest=Join-Path $outDir ("{0}_{1}.png" -f $key,$tag)
            $b=[Drawing.Bitmap]::new($w,$h,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $g=[Drawing.Graphics]::FromImage($b)
            try {
                $g.CompositingMode='SourceCopy'
                $g.InterpolationMode='HighQualityBicubic'
                $g.PixelOffsetMode='Half'
                $g.DrawImage($canvas,[Drawing.Rectangle]::new(0,0,$w,$h),[Drawing.Rectangle]::new(0,0,1248,432),[Drawing.GraphicsUnit]::Pixel)
                $g.Flush()
                $b.Save($dest,[Drawing.Imaging.ImageFormat]::Png)
            } finally { $g.Dispose();$b.Dispose() }
            $x=if ($id%2 -eq 0) {34} else {783}
            [ordered]@{atlas=$sheet;key=$key;subject=$subject;filename=[IO.Path]::GetFileName($dest);scale=$tag;width=$w;height=$h;source_xywh=@($x,$m[7],720,($m[8]+96-$m[7]));halo_center_px=@(($m[0]*$k),($m[1]*$k));halo_radius_px=($m[2]*$k);sha256=(Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash.ToLowerInvariant()}
        }
    } finally { $canvas.Dispose() }
}

