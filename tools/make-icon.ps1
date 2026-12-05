# Generates icon.png (256x256): a play button between code brackets (recompiled game).
# Original artwork for this plugin, not affiliated with RecompLauncher's branding.
param([string]$Out = (Join-Path $PSScriptRoot "..\icon.png"), [int]$Size = 256)

Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap $Size, $Size
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)
$s = $Size / 256.0

# Rounded square background with diagonal gradient
$r = 56 * $s; $pad = 8 * $s; $w = $Size - 2 * $pad
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$path.AddArc($pad, $pad, $r, $r, 180, 90)
$path.AddArc($pad + $w - $r, $pad, $r, $r, 270, 90)
$path.AddArc($pad + $w - $r, $pad + $w - $r, $r, $r, 0, 90)
$path.AddArc($pad, $pad + $w - $r, $r, $r, 90, 90)
$path.CloseFigure()
$bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF $Size, $Size), ([System.Drawing.Color]::FromArgb(255, 88, 64, 214)), ([System.Drawing.Color]::FromArgb(255, 20, 170, 190))
$g.FillPath($bg, $path)

# Code brackets  <  >
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(235, 255, 255, 255)), (20 * $s)
$pen.StartCap = $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
$g.DrawLines($pen, [System.Drawing.PointF[]]@((New-Object System.Drawing.PointF (78*$s), (78*$s)), (New-Object System.Drawing.PointF (42*$s), (128*$s)), (New-Object System.Drawing.PointF (78*$s), (178*$s))))
$g.DrawLines($pen, [System.Drawing.PointF[]]@((New-Object System.Drawing.PointF (178*$s), (78*$s)), (New-Object System.Drawing.PointF (214*$s), (128*$s)), (New-Object System.Drawing.PointF (178*$s), (178*$s))))

# Play triangle (rounded)
$tri = New-Object System.Drawing.Drawing2D.GraphicsPath
$tri.AddPolygon([System.Drawing.PointF[]]@((New-Object System.Drawing.PointF (106*$s), (88*$s)), (New-Object System.Drawing.PointF (166*$s), (128*$s)), (New-Object System.Drawing.PointF (106*$s), (168*$s))))
$tpen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), (14 * $s)
$tpen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
$g.FillPath([System.Drawing.Brushes]::White, $tri)
$g.DrawPath($tpen, $tri)

$g.Dispose()
$bmp.Save((Resolve-Path -LiteralPath (Split-Path $Out)).Path + "\" + (Split-Path $Out -Leaf), [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Host "Icon written to $Out"
