param([string]$Out = "$PSScriptRoot\..\..\Assets\World\Places")
# Exportiert die Orts-Sprites (Schrein, Legendäre Schmiede, Türme, Heldengrab) für die neue Weltgrafik:
#   <Name>.png         Objekt (Palettenfarben, Eigenfarb-Umriss, ohne Dithering)
#   <Name>_shadow.png  Schlagschatten-Maske (weiß = Schatten)
#   places.json        Fußpunkt und Schattenversatz (Format wie village.json)
# Leuchtende und bewegte Teile (Runen, Glut, Lampe, Wimpel) zeichnet das Spiel darüber.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path @("$PSScriptRoot\SceneGen.cs", "$PSScriptRoot\BiomeGen.cs", "$PSScriptRoot\VillageGen.cs", "$PSScriptRoot\PlaceGen.cs") -ReferencedAssemblies System.Drawing
[SceneGen]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path

$entries = New-Object System.Collections.ArrayList
$list = [ordered]@{
    "Shrine"        = "shrine"
    "Forge_Hearth"  = "forge_hearth"
    "Forge_Pillar"  = "forge_pillar"
    "Forge_Anvil"   = "forge_anvil"
    "Tower_Watch"   = "tower_watch"
    "Tower_Light"   = "tower_light"
    "Tower_Lookout" = "tower_lookout"
    "Tomb_Gate"     = "tomb_gate"
    "Crypt"         = "crypt"
    "Crypt_Door"    = "crypt_door"
    "Stele"         = "stele"
    "Grave_1"       = "grave_1"
    "Grave_2"       = "grave_2"
    "Grave_3"       = "grave_3"
    "Fence_H"       = "fence_h"
    "Fence_Post"    = "fence_post"
}
$seed = 500
foreach ($name in $list.Keys) {
    $seed++
    $sprite = [SceneGen]::Place($list[$name], $seed)
    $bmp = [SceneGen]::SpriteToBitmap($sprite)
    $bmp.Save("$Out\$name.png", [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $sh = [SceneGen]::ShadowToBitmap($sprite)
    if ($sh -ne $null) { $sh.Save("$Out\${name}_shadow.png", [System.Drawing.Imaging.ImageFormat]::Png); $sh.Dispose() }
    [void]$entries.Add([ordered]@{
        name = $name; kind = "place"; w = $sprite.W; h = $sprite.H
        baseX = $sprite.BaseX; baseY = $sprite.BaseY
        shadow = ($sh -ne $null); shX = $sprite.ShX; shY = $sprite.ShY
    })
    "{0,-16} {1}x{2}" -f $name, $sprite.W, $sprite.H
}
$json = ConvertTo-Json -InputObject @($entries) -Depth 3
[System.IO.File]::WriteAllText("$Out\places.json", $json, (New-Object System.Text.UTF8Encoding($false)))
"-> $Out  (" + $entries.Count + " Objekte)"
