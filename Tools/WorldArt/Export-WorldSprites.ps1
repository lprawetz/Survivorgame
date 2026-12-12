param([string]$Out = "$PSScriptRoot\..\..\Assets\World\Objects")
# Exportiert Bäume, Büsche und Felsen der Stilprobe als einzelne Sprites fürs Spiel:
#   <Name>.png         Objekt (Palettenfarben, Umriss Neutral_1, ohne Dithering)
#   <Name>_shadow.png  Schlagschatten-Maske (weiß = Schatten)
#   objects.json       Fußpunkt, Schattenversatz, Kollisionsradius, Art
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path "$PSScriptRoot\SceneGen.cs" -ReferencedAssemblies System.Drawing
[SceneGen]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path

$entries = New-Object System.Collections.ArrayList
function Save-Obj($name, $kind, $sprite, [double]$radius) {
    $bmp = [SceneGen]::SpriteToBitmap($sprite)
    $bmp.Save("$Out\$name.png", [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $sh = [SceneGen]::ShadowToBitmap($sprite)
    if ($sh -ne $null) { $sh.Save("$Out\${name}_shadow.png", [System.Drawing.Imaging.ImageFormat]::Png); $sh.Dispose() }
    [void]$entries.Add([ordered]@{
        name = $name; kind = $kind; w = $sprite.W; h = $sprite.H
        baseX = $sprite.BaseX; baseY = $sprite.BaseY
        shadow = ($sh -ne $null); shX = $sprite.ShX; shY = $sprite.ShY
        radius = [math]::Round($radius, 1)
    })
    "{0,-8} {1,-6} {2}x{3}" -f $name, $kind, $sprite.W, $sprite.H
}

# Bäume (~260–330 px hoch, wie in der Stilprobe)
$trees = @(@(7, 310), @(19, 270), @(53, 300), @(67, 285), @(89, 330), @(101, 260))
$i = 1; foreach ($t in $trees) { Save-Obj ("Tree$i") "tree" ([SceneGen]::Tree2($t[0], $t[1], $false)) ($t[1] * 0.055); $i++ }
# Büsche (begehbar, keine Kollision)
$bushes = @(@(31, 120), @(43, 100), @(59, 110), @(71, 115))
$i = 1; foreach ($b in $bushes) { Save-Obj ("Bush$i") "bush" ([SceneGen]::Tree2($b[0], $b[1], $true)) 0; $i++ }
# Felsen
$rocks = @(@(3, 56, 32, 50), @(37, 40, 24, 36), @(11, 28, 17, 26), @(23, 17, 10, 15))
$i = 1; foreach ($r in $rocks) { Save-Obj ("Rock$i") "rock" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.8); $i++ }

$json = ConvertTo-Json -InputObject @($entries) -Depth 3
[System.IO.File]::WriteAllText("$Out\objects.json", $json, (New-Object System.Text.UTF8Encoding($false)))
"-> $Out"
