param([string]$Out = "$PSScriptRoot\..\..\Assets\World\Camps", [string]$Only = "")
# Exportiert die Händlerlager (Tools/WorldArt/CampGen.cs):
#   <Name>.png         Objekt; bei Bildfolgen alle Bilder nebeneinander (frames × w)
#   <Name>_shadow.png  Schlagschatten-Maske (vom ersten Bild)
#   camps.json         Fußpunkt, Schatten, Bildzahl, Grundfläche (foot = x0,y0,x1,y1) und Ankerpunkte
#                      (anchors = "name:x,y;…" relativ zum Fußpunkt, Bildschirm)
# -Only <Name> exportiert nur Teile, deren Name so beginnt (ohne camps.json) – zum schnellen Ansehen.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path @("$PSScriptRoot\SceneGen.cs", "$PSScriptRoot\BiomeGen.cs", "$PSScriptRoot\VillageGen.cs", "$PSScriptRoot\CampGen.cs") -ReferencedAssemblies System.Drawing
[SceneGen]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path

$entries = New-Object System.Collections.ArrayList
function Save-Part($name, $kind, [scriptblock]$make, [int]$frames = 1) {
    if ($Only -and -not $name.StartsWith($Only)) { return }
    $sprites = @(); for ($f = 0; $f -lt $frames; $f++) { $sprites += , (& $make $f) }
    $first = $sprites[0]
    $anchors = [SceneGen]::CLastAnchors; $foot = [SceneGen]::CLastFoot
    $sheet = New-Object System.Drawing.Bitmap(($first.W * $frames), $first.H, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($sheet)
    for ($f = 0; $f -lt $frames; $f++) {
        $bmp = [SceneGen]::SpriteToBitmap($sprites[$f]); $g.DrawImageUnscaled($bmp, $f * $first.W, 0); $bmp.Dispose()
    }
    $g.Dispose()
    $sheet.Save("$Out\$name.png", [System.Drawing.Imaging.ImageFormat]::Png); $sheet.Dispose()
    $sh = $null
    if ($first.ShadowMask -ne $null) { $sh = [SceneGen]::ShadowToBitmap($first) }
    if ($sh -ne $null) { $sh.Save("$Out\${name}_shadow.png", [System.Drawing.Imaging.ImageFormat]::Png); $sh.Dispose() }
    [void]$entries.Add([ordered]@{
        name = $name; kind = $kind; frames = $frames; w = $first.W; h = $first.H
        baseX = $first.BaseX; baseY = $first.BaseY
        shadow = ($sh -ne $null); shX = $first.ShX; shY = $first.ShY
        foot = $foot; anchors = $anchors
    })
    "{0,-18} {1,-9} {2}x{3} x{4}" -f $name, $kind, $first.W, $first.H, $frames
}

# Tiere (je Blickrichtung, 6 Bilder: Kopf oben, Schweif links/rechts, Kopf halb, grasen ×2)
$seed = 500
foreach ($a in @("horse", "donkey", "mule", "camel", "reindeer")) {
    $an = $a.Substring(0, 1).ToUpper() + $a.Substring(1)
    $seed++
    foreach ($dir in @("L", "R")) {
        $left = ($dir -eq "L"); $s = $seed
        Save-Part "${an}_$dir" "animal" { param($f) [SceneGen]::Animal($a, $left, $f, $s) } ([SceneGen]::AnimalFrames)
    }
}
# Händler je Lager (Stand ×2, Winken ×2)
foreach ($o in @("wagen", "wueste", "wald", "frost", "sumpf", "berg")) {
    $seed++; $s = $seed
    Save-Part "Trader_$o" "trader" { param($f) [SceneGen]::Trader($o, $f, $s) } ([SceneGen]::TraderFrames)
}
# Fährmann der Fähren (je Fahrtrichtung: Stand, vier Bilder Staken)
$dirNames = @("E", "S", "W", "N")
for ($d = 0; $d -lt 4; $d++) { $dd = $d; Save-Part "Ferryman_$($dirNames[$d])" "ferryman" { param($f) [SceneGen]::Ferryman($dd, $f, 640) } ([SceneGen]::FerrymanFrames) }
# Bauten
Save-Part "Wagon"       "structure" { param($f) [SceneGen]::Wagon(601) }
Save-Part "Canopy"      "structure" { param($f) [SceneGen]::Canopy(602) }
Save-Part "Tent_Canvas" "structure" { param($f) [SceneGen]::Tent($false, 603) }
Save-Part "Tent_Hide"   "structure" { param($f) [SceneGen]::Tent($true, 604) }
Save-Part "Yurt"        "structure" { param($f) [SceneGen]::Yurt(605) }
Save-Part "Sled"        "structure" { param($f) [SceneGen]::Sled(606) }
Save-Part "LeanTo"      "structure" { param($f) [SceneGen]::LeanTo(607) }
Save-Part "Punt"        "structure" { param($f) [SceneGen]::Punt(608) }
Save-Part "FireBase"      "prop" { param($f) [SceneGen]::FireBase($false, 611) }
Save-Part "FireBase_Snow" "prop" { param($f) [SceneGen]::FireBase($true, 612) }
Save-Part "Cauldron"    "prop" { param($f) [SceneGen]::Cauldron(613) }
Save-Part "Brazier"     "prop" { param($f) [SceneGen]::Brazier(614) }
Save-Part "LanternPost" "prop" { param($f) [SceneGen]::LanternPost(615) }
Save-Part "ArmorStand"  "prop" { param($f) [SceneGen]::ArmorStand(616) }
Save-Part "Sacks"       "prop" { param($f) [SceneGen]::Sacks(617) }
for ($c = 0; $c -lt 5; $c++) { $cc = $c; Save-Part "Table_$c" "prop" { param($f) [SceneGen]::Table($cc, 620 + $cc) } }
# Bewegte Kleinteile
Save-Part "Flame_L" "flame" { param($f) [SceneGen]::Flame(1.0, $f, 631) } ([SceneGen]::FlameFrames)
Save-Part "Flame_S" "flame" { param($f) [SceneGen]::Flame(0.6, $f, 632) } ([SceneGen]::FlameFrames)
for ($c = 0; $c -lt 3; $c++) { $cc = $c; Save-Part "Pennant_$c" "pennant" { param($f) [SceneGen]::Pennant($cc, $f) } ([SceneGen]::PennantFrames) }
Save-Part "HangLantern" "lantern" { param($f) [SceneGen]::HangLantern($f) } ([SceneGen]::LanternFrames)

if (-not $Only) {
    $json = ConvertTo-Json -InputObject @($entries) -Depth 3
    [System.IO.File]::WriteAllText("$Out\camps.json", $json, (New-Object System.Text.UTF8Encoding($false)))
}
"-> $Out  (" + $entries.Count + " Teile)"
