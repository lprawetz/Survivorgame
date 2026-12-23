param([string]$Out = "$PSScriptRoot\..\..\Assets\World\Village", [string]$Only = "")
# Exportiert die Dorf-Sprites (Häuser, Mauerstücke, Torpfosten, Requisiten, Steg, Boot) in allen Baustilen:
#   <Name>.png         Objekt (Palettenfarben, Eigenfarb-Umriss, ohne Dithering)
#   <Name>_shadow.png  Schlagschatten-Maske (weiß = Schatten)
#   village.json       Fußpunkt, Schatten, Grundfläche (fw/fd), Türversatz, Kaminpositionen, Kollisionsradius
#
# kind: house | wall | gate | prop | pier | boat
# Baustile: holz (Wald), fachwerk (Wiese), stein (Berge), lehm (Halbwüste), frost (Kälte), schilf (Sumpf)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path @("$PSScriptRoot\SceneGen.cs", "$PSScriptRoot\BiomeGen.cs", "$PSScriptRoot\VillageGen.cs") -ReferencedAssemblies System.Drawing
[SceneGen]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path

$entries = New-Object System.Collections.ArrayList
function Save-Obj($name, $kind, $style, $sprite, [double]$radius, $extra) {
    $bmp = [SceneGen]::SpriteToBitmap($sprite)
    $bmp.Save("$Out\$name.png", [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $sh = [SceneGen]::ShadowToBitmap($sprite)
    if ($sh -ne $null) { $sh.Save("$Out\${name}_shadow.png", [System.Drawing.Imaging.ImageFormat]::Png); $sh.Dispose() }
    $e = [ordered]@{
        name = $name; kind = $kind; style = $style; w = $sprite.W; h = $sprite.H
        baseX = $sprite.BaseX; baseY = $sprite.BaseY
        shadow = ($sh -ne $null); shX = $sprite.ShX; shY = $sprite.ShY
        radius = [math]::Round($radius, 1)
    }
    if ($extra) { foreach ($k in $extra.Keys) { $e[$k] = $extra[$k] } }
    [void]$entries.Add($e)
    "{0,-22} {1,-6} {2}x{3}" -f $name, $kind, $sprite.W, $sprite.H
}

$styles = @("holz", "fachwerk", "stein", "lehm", "frost", "schilf")
if ($Only) { $styles = @($Only) }
$seed = 100
foreach ($st in $styles) {
    $S = $st.Substring(0, 1).ToUpper() + $st.Substring(1)
    # Häuser: klein (2 Varianten), mittel (2), groß (1)
    foreach ($size in 0, 1, 2) {
        $variants = if ($size -eq 2) { 1 } else { 2 }
        for ($v = 1; $v -le $variants; $v++) {
            $seed++
            $sp = [SceneGen]::House($st, $size, $seed)
            $sizeName = @("S", "M", "L")[$size]
            Save-Obj "House_${S}_${sizeName}$v" "house" $st $sp 0 ([ordered]@{
                size = $size; fw = [SceneGen]::VLastFW; fd = [SceneGen]::VLastFD; doorX = [SceneGen]::VLastDoorX; smoke = [SceneGen]::VLastSmoke })
        }
    }
    # Mauerstücke (3 Varianten), Torpfosten
    for ($v = 1; $v -le 3; $v++) { $seed++; Save-Obj "Wall_${S}_$v" "wall" $st ([SceneGen]::WallPiece($st, $seed)) 0 $null }
    $seed++; Save-Obj "Gate_${S}" "gate" $st ([SceneGen]::GatePost($st, $seed)) 22 $null
    # Requisiten je Stil
    $seed++; Save-Obj "Well_${S}" "prop" $st ([SceneGen]::Prop("well", $st, $seed)) 32 ([ordered]@{ prop = "well" })
    $seed++; Save-Obj "Stall_${S}" "prop" $st ([SceneGen]::Prop("stall", $st, $seed)) 0 ([ordered]@{ prop = "stall"; fw = 116; fd = 30 })
}

if (-not $Only) {
    # Stilübergreifende Requisiten
    $i = 1; foreach ($s in 1, 2) { Save-Obj "Barrel$i" "prop" "" ([SceneGen]::Prop("barrel", "holz", 300 + $s)) 12 ([ordered]@{ prop = "barrel" }); $i++ }
    Save-Obj "Crates1" "prop" "" ([SceneGen]::Prop("crates", "holz", 311)) 24 ([ordered]@{ prop = "crates" })
    Save-Obj "Hay1" "prop" "" ([SceneGen]::Prop("hay", "holz", 321)) 30 ([ordered]@{ prop = "hay" })
    Save-Obj "Woodpile1" "prop" "" ([SceneGen]::Prop("woodpile", "holz", 331)) 26 ([ordered]@{ prop = "woodpile" })
    Save-Obj "Lantern1" "prop" "" ([SceneGen]::Prop("lantern", "holz", 341)) 6 ([ordered]@{ prop = "lantern" })
    Save-Obj "Anvil1" "prop" "" ([SceneGen]::Prop("anvil", "holz", 351)) 16 ([ordered]@{ prop = "anvil" })
    Save-Obj "Pier_H" "pier" "" ([SceneGen]::Pier($false, 361)) 0 $null
    Save-Obj "Pier_V" "pier" "" ([SceneGen]::Pier($true, 362)) 0 $null
    Save-Obj "Boat_H" "boat" "" ([SceneGen]::Boat($false, 371)) 0 $null
    Save-Obj "Boat_V" "boat" "" ([SceneGen]::Boat($true, 372)) 0 $null
    Save-Obj "Ferry_H" "boat" "" ([SceneGen]::Ferry($false, 381)) 0 $null   # Fähre zur Grabinsel
    Save-Obj "Ferry_V" "boat" "" ([SceneGen]::Ferry($true, 381)) 0 $null

    $json = ConvertTo-Json -InputObject @($entries) -Depth 3
    [System.IO.File]::WriteAllText("$Out\village.json", $json, (New-Object System.Text.UTF8Encoding($false)))
}
"-> $Out  (" + $entries.Count + " Objekte)"
