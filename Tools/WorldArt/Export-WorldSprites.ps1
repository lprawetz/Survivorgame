param([string]$Out = "$PSScriptRoot\..\..\Assets\World\Objects")
# Exportiert Bäume, Büsche, Felsen und Biom-Objekte der Stilprobe als einzelne Sprites fürs Spiel:
#   <Name>.png         Objekt (Palettenfarben, Umriss in dunkler Eigenfarbe, ohne Dithering)
#   <Name>_shadow.png  Schlagschatten-Maske (weiß = Schatten)
#   objects.json       Fußpunkt, Schattenversatz, Kollisionsradius, Art (kind) und Gruppe (set)
#
# kind: tree = wiegt im Wind, Krone blendet aus, Stamm-Kollision
#       bush = wiegt leicht, keine Kollision
#       post = steht fest (Kaktus, toter Baum, Stoßzahn), blendet aus, Stamm-Kollision
#       rock = Fels-Kollision (Radius 0 = begehbar, z. B. Rippen)
# set:  Gruppe, aus der WorldArtLayer je Biom wählt (leaf, bush, rock, pine, cactus …)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path @("$PSScriptRoot\SceneGen.cs", "$PSScriptRoot\BiomeGen.cs") -ReferencedAssemblies System.Drawing
[SceneGen]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path

$entries = New-Object System.Collections.ArrayList
function Save-Obj($name, $kind, $set, $sprite, [double]$radius) {
    $bmp = [SceneGen]::SpriteToBitmap($sprite)
    $bmp.Save("$Out\$name.png", [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $sh = [SceneGen]::ShadowToBitmap($sprite)
    if ($sh -ne $null) { $sh.Save("$Out\${name}_shadow.png", [System.Drawing.Imaging.ImageFormat]::Png); $sh.Dispose() }
    [void]$entries.Add([ordered]@{
        name = $name; kind = $kind; set = $set; w = $sprite.W; h = $sprite.H
        baseX = $sprite.BaseX; baseY = $sprite.BaseY
        shadow = ($sh -ne $null); shX = $sprite.ShX; shY = $sprite.ShY
        radius = [math]::Round($radius, 1)
    })
    "{0,-12} {1,-5} {2,-10} {3}x{4}" -f $name, $kind, $set, $sprite.W, $sprite.H
}
function Reset { [SceneGen]::ResetOverrides() }

# ── Wiese & Wald (unverändert) ──────────────────────────────────────────────
# Bäume (~260–330 px hoch, wie in der Stilprobe)
$trees = @(@(7, 310), @(19, 270), @(53, 300), @(67, 285), @(89, 330), @(101, 260))
$i = 1; foreach ($t in $trees) { Save-Obj ("Tree$i") "tree" "leaf" ([SceneGen]::Tree2($t[0], $t[1], $false)) ($t[1] * 0.055); $i++ }
# Büsche (begehbar, keine Kollision)
$bushes = @(@(31, 120), @(43, 100), @(59, 110), @(71, 115))
$i = 1; foreach ($b in $bushes) { Save-Obj ("Bush$i") "bush" "bush" ([SceneGen]::Tree2($b[0], $b[1], $true)) 0; $i++ }
# Felsen
$rocks = @(@(3, 56, 32, 50), @(37, 40, 24, 36), @(11, 28, 17, 26), @(23, 17, 10, 15))
$i = 1; foreach ($r in $rocks) { Save-Obj ("Rock$i") "rock" "rock" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.8); $i++ }

# ── Nadelbäume (Hochweide, Kältesteppe) und verschneit (Eis, Frostküste) ──────
$i = 1; foreach ($t in @(@(3, 300), @(13, 270), @(21, 320), @(33, 250))) { Save-Obj ("Pine$i") "tree" "pine" ([SceneGen]::Pine($t[0], $t[1], $false)) ($t[1] * 0.05); $i++ }
$i = 1; foreach ($t in @(@(5, 290), @(17, 260), @(29, 310), @(41, 240))) { Save-Obj ("SnowPine$i") "tree" "snowpine" ([SceneGen]::Pine($t[0], $t[1], $true)) ($t[1] * 0.05); $i++ }
# Schneebüsche
[SceneGen]::LeafOverride = @("Gras_1", "Gras_2", "Kuehlgrau_3", "Wind_2", "Wind_3", "Wind_4", "Neutral_7")
$i = 1; foreach ($b in @(@(31, 100), @(43, 85), @(59, 95))) { Save-Obj ("SnowBush$i") "bush" "snowbush" ([SceneGen]::Tree2($b[0], $b[1], $true)) 0; $i++ }
Reset

# ── Sumpf: Moosbäume, tote Bäume, Schilf ────────────────────────────────────
[SceneGen]::LeafOverride = @("Gras_1", "Stein_1", "Gras_2", "Stein_2", "Gras_3", "Gras_4"); [SceneGen]::BarkOverride = [SceneGen]::SwampBark
$i = 1; foreach ($t in @(@(19, 260), @(67, 240), @(101, 280))) { Save-Obj ("SwampTree$i") "tree" "swamptree" ([SceneGen]::Tree2($t[0], $t[1], $false)) ($t[1] * 0.055); $i++ }
Reset
[SceneGen]::NoLeaves = $true; [SceneGen]::BarkOverride = [SceneGen]::SwampBark
$i = 1; foreach ($t in @(@(7, 240), @(53, 210), @(89, 260))) { Save-Obj ("DeadTree$i") "post" "deadtree" ([SceneGen]::Tree2($t[0], $t[1], $false)) ($t[1] * 0.05); $i++ }
[SceneGen]::BarkOverride = [SceneGen]::CharBark
$i = 1; foreach ($t in @(@(11, 220), @(23, 190), @(37, 250))) { Save-Obj ("CharTree$i") "post" "chartree" ([SceneGen]::Tree2($t[0], $t[1], $false)) ($t[1] * 0.05); $i++ }
Reset
$i = 1; foreach ($r in @(@(3, 100), @(9, 85), @(15, 110))) { Save-Obj ("Reed$i") "bush" "reeds" ([SceneGen]::Reeds($r[0], $r[1], $false)) 0; $i++ }
$i = 1; foreach ($r in @(@(4, 90), @(12, 80))) { Save-Obj ("DryReed$i") "bush" "dryreeds" ([SceneGen]::Reeds($r[0], $r[1], $true)) 0; $i++ }

# ── Wüste / Halbwüste: Kakteen, Dornbüsche, Sandstein ───────────────────────
$i = 1; foreach ($c in @(@(3, 150, $true), @(8, 120, $false), @(14, 170, $false), @(21, 100, $true))) { Save-Obj ("Cactus$i") "post" "cactus" ([SceneGen]::Cactus($c[0], $c[1], $c[2])) ($c[1] * 0.085); $i++ }
[SceneGen]::LeafOverride = [SceneGen]::DryLeafRamp
$i = 1; foreach ($b in @(@(71, 90), @(73, 75), @(79, 105))) { Save-Obj ("DryBush$i") "bush" "drybush" ([SceneGen]::Tree2($b[0], $b[1], $true)) 0; $i++ }
Reset
[SceneGen]::RockOverride = @("Erde_1", "Erde_2", "Erde_3", "Erde_4", "Erde_5", "Neutral_7"); [SceneGen]::NoMoss = $true; [SceneGen]::NoBlades = $true
$i = 1; foreach ($r in @(@(41, 50, 30, 44), @(43, 34, 20, 30), @(47, 20, 12, 16))) { Save-Obj ("Sandstone$i") "rock" "sandstone" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.8); $i++ }
Reset

# ── Vulkan & Asche: Basalt mit Glutrissen, Aschefelsen ──────────────────────
[SceneGen]::RockOverride = @("Neutral_1", "Neutral_2", "Tiefbraun_1", "Neutral_3", "Stein_1", "Neutral_4"); [SceneGen]::Cracks = @("Feuer_2", "Feuer_3", "Bernstein_3", "Bernstein_4"); [SceneGen]::NoBlades = $true
$i = 1; foreach ($r in @(@(3, 50, 30, 46), @(17, 38, 22, 52), @(29, 24, 14, 20))) { Save-Obj ("Basalt$i") "rock" "basalt" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.8); $i++ }
Reset
[SceneGen]::NoMoss = $true; [SceneGen]::NoBlades = $true
$i = 1; foreach ($r in @(@(51, 42, 26, 34), @(53, 26, 16, 22), @(57, 16, 10, 13))) { Save-Obj ("AshRock$i") "rock" "ashrock" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.8); $i++ }
Reset

# ── Eis: Eisblöcke, Kristalle, verschneite Felsen ───────────────────────────
[SceneGen]::RockOverride = @("Kuehlgrau_2", "Kuehlgrau_3", "Wind_1", "Wind_2", "Wind_3", "Wind_4", "Neutral_7"); [SceneGen]::NoMoss = $true; [SceneGen]::NoBlades = $true
$i = 1; foreach ($r in @(@(5, 46, 28, 40), @(19, 30, 18, 30), @(31, 18, 11, 14))) { Save-Obj ("IceRock$i") "rock" "icerock" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.8); $i++ }
[SceneGen]::RockOverride = @("Wasser_2", "Wasser_3", "Wasser_4", "Wasser_5", "Wasser_6", "Wind_4")
$i = 1; foreach ($r in @(@(5, 20, 12, 80), @(13, 15, 10, 60))) { Save-Obj ("Crystal$i") "rock" "crystal" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.9); $i++ }
Reset
[SceneGen]::RockOverride = @("Kuehlgrau_1", "Kuehlgrau_2", "Kuehlgrau_3", "Wind_1", "Wind_2", "Wind_3"); [SceneGen]::TopRamp = [SceneGen]::SnowRamp; [SceneGen]::TopAmount = 0.38; [SceneGen]::NoBlades = $true
$i = 1; foreach ($r in @(@(7, 52, 30, 50), @(25, 36, 22, 40), @(35, 22, 13, 18))) { Save-Obj ("SnowRock$i") "rock" "snowrock" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.8); $i++ }
Reset

# ── Berge: große Felsbrocken ────────────────────────────────────────────────
$i = 1; foreach ($r in @(@(61, 84, 48, 96), @(73, 66, 40, 120))) { Save-Obj ("Boulder$i") "rock" "boulder" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.75); $i++ }

# ── Drachenfriedhof: Rippen, Stoßzähne, Knochenbrocken ──────────────────────
$i = 1; foreach ($r in @(@(3, 300), @(7, 240))) { Save-Obj ("Ribs$i") "rock" "ribs" ([SceneGen]::RibCage($r[0], $r[1])) 0; $i++ }
$i = 1; foreach ($t in @(@(3, 180), @(8, 140))) { Save-Obj ("Tusk$i") "post" "tusk" ([SceneGen]::Tusk($t[0], $t[1])) ($t[1] * 0.06); $i++ }
[SceneGen]::RockOverride = [SceneGen]::BoneRamp; [SceneGen]::NoMoss = $true; [SceneGen]::NoBlades = $true
$i = 1; foreach ($r in @(@(83, 40, 26, 30), @(87, 22, 14, 16))) { Save-Obj ("BoneRock$i") "rock" "bonerock" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.8); $i++ }
Reset

# ── Insel: Palmen ───────────────────────────────────────────────────────────
$i = 1; foreach ($t in @(@(3, 300), @(11, 260), @(19, 320))) { Save-Obj ("Palm$i") "tree" "palm" ([SceneGen]::Palm($t[0], $t[1])) ($t[1] * 0.03); $i++ }

# ── Grab der Helden: Steinmale mit Glimmmoos (Obelisk-Türkis) ──────────────
[SceneGen]::RockOverride = @("Neutral_2", "Kuehlgrau_2", "Kuehlgrau_3", "Wind_1", "Wind_2", "Wind_3"); [SceneGen]::TopRamp = @("Tuerkis_1", "Tuerkis_2", "Tuerkis_3", "Tuerkis_4"); [SceneGen]::TopAmount = 0.48; [SceneGen]::AllowTuerkis = $true
$i = 1; foreach ($r in @(@(9, 18, 12, 90), @(27, 22, 14, 70), @(45, 15, 10, 56))) { Save-Obj ("Monolith$i") "rock" "monolith" ([SceneGen]::Rock2($r[0], $r[1], $r[2], $r[3])) ($r[1] * 0.9); $i++ }
Reset

$json = ConvertTo-Json -InputObject @($entries) -Depth 3
[System.IO.File]::WriteAllText("$Out\objects.json", $json, (New-Object System.Text.UTF8Encoding($false)))
"-> $Out  (" + $entries.Count + " Objekte)"
