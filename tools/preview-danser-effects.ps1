# Generates a mathematical reference image without starting osu! or a graphics backend.
param([string]$OutputPath = (Join-Path $PSScriptRoot '../docs/images/danser-effects.png'))

Add-Type -AssemblyName System.Drawing
$bitmap = [System.Drawing.Bitmap]::new(1500, 680)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.Color]::FromArgb(18, 22, 33))
$font = [System.Drawing.Font]::new('Segoe UI', 19)
$small = [System.Drawing.Font]::new('Segoe UI', 12)
$white = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(225, 233, 245))
$muted = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(150, 164, 190))
$grid = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(65, 81, 110), 1)
$object = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(100, 210, 230), 3)
$cursorPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 104, 151), 3)
$graphics.DrawString('Cursor and camera: projection reference', $font, $white, 35, 25)
$graphics.DrawString('Calculated from the projection equations. This is not a gameplay capture.', $small, $muted, 36, 67)

function Get-ProjectedPoint([double]$X, [double]$Y, [int]$Panel, [double]$Tilt, [double]$Fisheye, [double]$Follow) {
    $px = $X / 512 - 0.5
    $py = $Y / 512 - 0.375
    $ax = 0.6 * $Tilt * [Math]::PI / 180
    $ay = -0.75 * $Tilt * [Math]::PI / 180
    $rx = [Math]::Cos($ay) * $px + [Math]::Sin($ay) * [Math]::Sin($ax) * $py
    $ry = [Math]::Cos($ax) * $py
    $rz = -[Math]::Sin($ay) * $px + [Math]::Cos($ay) * [Math]::Sin($ax) * $py
    $qx = $rx * 2 / (2 + $rz) + 0.75 * $Follow
    $qy = $ry * 2 / (2 + $rz) + 0.6 * 0.75 * $Follow
    $radial = 1 + $Fisheye * ($qx * $qx + $qy * $qy)
    return [System.Drawing.PointF]::new([float](250 + $Panel * 500 + $qx * 350 * $radial), [float](325 + $qy * 350 * $radial))
}

$variants = @(
    @{Title='Effects off'; Tilt=0; Fisheye=0; Follow=0; Caption='Original field and cursor'},
    @{Title='Default settings'; Tilt=5; Fisheye=0.08; Follow=0.08; Caption='5 deg limit / fisheye 0.08 / follow 8%'},
    @{Title='Stronger camera'; Tilt=15; Fisheye=0.5; Follow=0.08; Caption='15 deg limit / fisheye 0.5 / follow 8%'}
)
for ($panel = 0; $panel -lt 3; $panel++) {
    $v = $variants[$panel]
    $graphics.DrawString($v.Title, $font, $white, 35 + 500 * $panel, 120)
    for ($x = 0; $x -le 512; $x += 64) {
        $points = for ($y = 0; $y -le 384; $y += 8) { Get-ProjectedPoint $x $y $panel $v.Tilt $v.Fisheye $v.Follow }
        $graphics.DrawLines($grid, [System.Drawing.PointF[]]$points)
    }
    for ($y = 0; $y -le 384; $y += 64) {
        $points = for ($x = 0; $x -le 512; $x += 8) { Get-ProjectedPoint $x $y $panel $v.Tilt $v.Fisheye $v.Follow }
        $graphics.DrawLines($grid, [System.Drawing.PointF[]]$points)
    }
    foreach ($centre in @(@(100,110), @(256,192), @(400,285))) {
        $points = for ($i = 0; $i -le 64; $i++) {
            $angle = 2 * [Math]::PI * $i / 64
            Get-ProjectedPoint ($centre[0] + 30 * [Math]::Cos($angle)) ($centre[1] + 30 * [Math]::Sin($angle)) $panel $v.Tilt $v.Fisheye $v.Follow
        }
        $graphics.DrawLines($object, [System.Drawing.PointF[]]$points)
    }
    $points = for ($i = 0; $i -le 64; $i++) {
        $angle = 2 * [Math]::PI * $i / 64
        $stretch = if ($panel -eq 0) { 1 } else { 1.35 }
        $scale = if ($panel -eq 0) { 1 } else { 1.3 }
        $localX = 12 * $scale * $stretch * [Math]::Cos($angle)
        $localY = 12 * $scale / $stretch * [Math]::Sin($angle)
        $rotation = 40 * [Math]::PI / 180
        Get-ProjectedPoint (448 + $localX * [Math]::Cos($rotation) - $localY * [Math]::Sin($rotation)) (307.2 + $localX * [Math]::Sin($rotation) + $localY * [Math]::Cos($rotation)) $panel $v.Tilt $v.Fisheye $v.Follow
    }
    $graphics.DrawLines($cursorPen, [System.Drawing.PointF[]]$points)
    $graphics.DrawString($v.Caption, $small, $muted, 35 + 500 * $panel, 520)
}
$graphics.DrawString('Pink: held cursor at 2000 osu!px/s. Cyan: object outlines. Grid: logical 512 x 384 field.', $small, $white, 36, 590)
$graphics.DrawString('Field and cursor use the same projection. Input coordinates remain on the original grid.', $small, $muted, 36, 620)
$bitmap.Save([System.IO.Path]::GetFullPath($OutputPath), [System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose()
$bitmap.Dispose()
foreach ($resource in @($font, $small, $white, $muted, $grid, $object, $cursorPen)) { $resource.Dispose() }
