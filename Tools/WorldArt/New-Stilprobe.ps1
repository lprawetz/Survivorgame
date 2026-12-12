param([string]$Out = "$PSScriptRoot\..\..\Docs\Stilprobe", [double]$Dither = 0.0)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path "$PSScriptRoot\SceneGen.cs" -ReferencedAssemblies System.Drawing
[SceneGen]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out | Out-Null

$objs = New-Object 'System.Collections.Generic.List[SceneGen+Placed]'
function Add-Obj($s, $x, $y) { $p = New-Object 'SceneGen+Placed'; $p.S = $s; $p.X = $x; $p.Y = $y; $objs.Add($p) }

# Baeume ~1.5x der 160x200-Basis = ~300 px hoch
$t1 = [SceneGen]::Tree2(7, 310, $false)
$t2 = [SceneGen]::Tree2(19, 270, $false)
$b1 = [SceneGen]::Tree2(31, 120, $true)
$b2 = [SceneGen]::Tree2(43, 100, $true)
$r1 = [SceneGen]::Rock2(3, 56, 32, 50)
$r2 = [SceneGen]::Rock2(11, 28, 17, 26)
$r3 = [SceneGen]::Rock2(23, 17, 10, 15)
Add-Obj $t1 290 360
Add-Obj $t2 880 280
Add-Obj $b1 520 470
Add-Obj $b2 1030 560
Add-Obj $r1 720 500
Add-Obj $r2 820 540
Add-Obj $r3 180 560
Add-Obj $r3 640 220

$fig = New-Object System.Drawing.Bitmap("$root\Assets\Characters\Earth\Rusk_sprite.png")
$usage = $null
$bmp = [SceneGen]::Compose($objs, $fig, 500, 360, $Dither, [ref]$usage)
$bmp.Save("$Out\Stilprobe.png", [System.Drawing.Imaging.ImageFormat]::Png)
$z = New-Object System.Drawing.Bitmap(1152, 648)
$g = [System.Drawing.Graphics]::FromImage($z); $g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'
$g.DrawImage($bmp, (New-Object System.Drawing.Rectangle(0,0,1152,648)), (New-Object System.Drawing.Rectangle(200,120,576,324)), [System.Drawing.GraphicsUnit]::Pixel); $g.Dispose()
$z.Save("$Out\Stilprobe_Zoom2x.png", [System.Drawing.Imaging.ImageFormat]::Png)
$usage.GetEnumerator() | Sort-Object Value -Descending | ForEach-Object { "{0,-14} {1}" -f $_.Key, $_.Value } | Select-Object -First 25
