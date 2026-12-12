param([string]$Out = "$PSScriptRoot\..\..\Docs\Stilprobe")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path "$PSScriptRoot\SceneGen.cs" -ReferencedAssemblies System.Drawing
[SceneGen]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
[SceneGen]::SW = 1920; [SceneGen]::SH = 800
function New-List { ,(New-Object 'System.Collections.Generic.List[SceneGen+Sprite]') }
$trees = New-List; foreach ($s in @(@(7,310),@(19,270),@(29,290),@(37,250),@(53,330),@(61,280))) { $trees.Add([SceneGen]::Tree2($s[0], $s[1], $false)) }
$bushes = New-List; foreach ($s in @(@(31,120),@(43,100),@(47,110))) { $bushes.Add([SceneGen]::Tree2($s[0], $s[1], $true)) }
[SceneGen]::LeafOverride = [SceneGen]::DryLeafRamp
$dry = New-List; foreach ($s in @(@(71,90),@(73,75),@(79,105))) { $dry.Add([SceneGen]::Tree2($s[0], $s[1], $true)) }
[SceneGen]::LeafOverride = $null
$rocks = New-List; $rocks.Add([SceneGen]::Rock2(3, 40, 24, 36)); $rocks.Add([SceneGen]::Rock2(11, 28, 17, 26)); $rocks.Add([SceneGen]::Rock2(23, 17, 10, 15)); $rocks.Add([SceneGen]::Rock2(5, 24, 15, 30))
[SceneGen]::MakeTransition()
$figX = 520; $figY = 470
$objs = [SceneGen]::PlaceTransition(4, $trees, $bushes, $dry, $rocks, $figX, $figY)
$fig = New-Object System.Drawing.Bitmap("$root\Assets\Characters\Earth\Rusk_sprite.png")
$usage = $null
$bmp = [SceneGen]::Compose($objs, $fig, $figX, $figY, 0.0, [ref]$usage)
$bmp.Save("$Out\Uebergang.png", [System.Drawing.Imaging.ImageFormat]::Png)
function Save-Zoom($x, $y, $name) {
  $z = New-Object System.Drawing.Bitmap(1152, 648)
  $g = [System.Drawing.Graphics]::FromImage($z); $g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'
  $g.DrawImage($bmp, (New-Object System.Drawing.Rectangle(0,0,1152,648)), (New-Object System.Drawing.Rectangle($x,$y,576,324)), [System.Drawing.GraphicsUnit]::Pixel); $g.Dispose()
  $z.Save("$Out\$name", [System.Drawing.Imaging.ImageFormat]::Png)
}
Save-Zoom 400 300 "Uebergang_Wiese-Wald_Zoom2x.png"
Save-Zoom 1150 300 "Uebergang_Wald-Halbwueste_Zoom2x.png"
"Objekte: " + $objs.Count
