<#
.SYNOPSIS
  Rechnet ein Bild auf die Spielpalette um (Standard: volle Auflösung, Floyd-Steinberg-Dithering).

.EXAMPLE
  # Standard-Umrechnung
  .\Tools\PaletteTools\Convert-Portrait.ps1 -Source Assets/Characters/Fire/Esmeralda_portrait.jpg -Output Assets/Characters/Fire/Esmeralda_portrait_pixel.png

.EXAMPLE
  # Thaliras finale Fassung exakt reproduzieren (Tiefblau + goldene Haut)
  .\Tools\PaletteTools\Convert-Portrait.ps1 -Source Assets/Characters/Water/Thalira_portrait.jpg -Output Thalira_test.png -Preset Thalira
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Output,
    [double]$Dithering = 0.8,   # 0 = aus; Stärke der Fehlerverteilung
    [double]$LWeight = 1.2,     # Gewichtung der Helligkeit beim Farbabgleich
    [int]$Size = 0,             # 0 = Originalgröße, sonst vorher auf Size x Size verkleinern
    [ValidateSet("Keine", "Thalira", "Esmeralda", "Rusk", "Vehyr", "Morvaine")][string]$Preset = "Keine",
    [string]$Palette = "Assets/Palette/Survivorgame_Palette.gpl",
    [string[]]$Exclude = @(),   # gesperrte Palettenfarben, z. B. -Exclude Kuehlgrau_1,Gefahr_4
    [int]$Pixelate = 0,         # 0 = aus, sonst Pixelraster (z. B. 128 -> 8-px-Blöcke bei 1024 px)
    [switch]$LowResDither,      # mit -Pixelate: im kleinen Raster dithern, dann vergrößern
    [int]$Smooth = 0,           # 0 = aus, sonst vor dem Verpixeln über Smooth x Smooth weichzeichnen
    [double]$Sharpen = 0,       # 0 = aus, sonst Helligkeit schärfen (nur OKLab-L, keine Farbsäume), z. B. 0.8
    [int]$SharpenSize = 128     # Weichzeichner-Raster fürs Schärfen (kleiner = gröbere Kanten werden betont)
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "../..")
function Get-RepoPath($p) { if ([IO.Path]::IsPathRooted($p)) { $p } else { Join-Path $root $p } }

Add-Type -AssemblyName System.Drawing
if (-not ("PortraitQuant" -as [type])) {
    Add-Type -TypeDefinition (Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot "PortraitQuant.cs")) -ReferencedAssemblies System.Drawing
}

[PortraitQuant]::LoadPalette((Get-RepoPath $Palette))
[PortraitQuant]::LWeight = $LWeight
$Exclude = @($Exclude | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
if ($Exclude.Count -gt 0) { [PortraitQuant]::ExcludeColors([string[]]$Exclude) }

$img = New-Object System.Drawing.Bitmap (Get-RepoPath $Source)
if ($Size -gt 0) {
    $small = [PortraitQuant]::Resize($img, $Size, $Size, [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic)
    $img.Dispose(); $img = $small
}

switch ($Preset) {
    "Thalira" {
        # Türkis -> Tiefblau (Lichter eisblau), Haut dunkler/goldener; siehe Docs/Palette_pro_Charakter.md (Umrechnung je Figur)
        [PortraitQuant]::ExcludeColors([string[]]@("Tiefbraun_1"))   # Farbe 65 kam erst später; so bleibt die Fassung bitgenau
        [PortraitQuant]::SkinDarken = 0.08
        [PortraitQuant]::SkinChromaCap = 0.065
        [PortraitQuant]::SkinPaleLimit = 0.05
        [PortraitQuant]::SkinHighlightDamp = 0.5
        [PortraitQuant]::SkinContrast = 1.0
        [PortraitQuant]::SkinMaxL = 0.97
        [PortraitQuant]::SkinMaxBand = 0.03
        $recolored = [PortraitQuant]::RecolorTarget($img, 150, 240, 255, 245, 0.16, 2.3, 1.3, -15, 90, 55, 7)
        $img.Dispose(); $img = $recolored
    }
    "Esmeralda" {
        # Hintergrund warm halten: kein blauschwarzes Kühlgrau, kein dunkles Grün; siehe Docs/Palette_pro_Charakter.md (Umrechnung je Figur)
        # Tiefbraun_1 (Farbe 65) gesperrt: Nutzer bevorzugt die Fassung mit leichtem Pflaumenstich im Hintergrund
        [PortraitQuant]::ExcludeColors([string[]]@("Kuehlgrau_1", "Gras_1", "Tiefbraun_1"))
    }
    "Rusk" {
        # Warme Schatten über Tiefbraun (kein Blau/Grün/Weinrot im Dunkeln), Lavarisse Richtung Bernstein; siehe Docs/Palette_pro_Charakter.md (Umrechnung je Figur)
        [PortraitQuant]::ExcludeColors([string[]]@("Kuehlgrau_1", "Gras_1", "Gefahr_1"))
        # Farbtöne 25–85°, ab Sättigung 0,04 -> Zielfarbton 65°, Sättigung ×2, Helligkeit +0,18
        $glow = [PortraitQuant]::BoostGlow($img, 25, 85, 0.04, 65, 2.0, 0.18)
        $img.Dispose(); $img = $glow
        # Gemalte Vorlage -> 4-px-Pixelraster wie Esmeralda, Helligkeit fein nachgeschärft
        $Pixelate = 256; $Sharpen = 0.8; $SharpenSize = 256
    }
    "Vehyr" {
        # Türkis bleibt XP/Obelisk vorbehalten, dunkles Gras machte den Umhang zu grün; siehe Docs/Palette_pro_Charakter.md (Umrechnung je Figur)
        [PortraitQuant]::ExcludeColors([string[]]@("Tuerkis_1", "Tuerkis_2", "Tuerkis_3", "Tuerkis_4", "Tuerkis_5", "Gras_1", "Gras_2"))
    }
    "Morvaine" {
        # Kein Grün/Türkis im nächtlichen Friedhof; Violett der Robe kräftiger (Tod-Reihe); siehe Docs/Palette_pro_Charakter.md (Umrechnung je Figur)
        [PortraitQuant]::ExcludeColors([string[]]@("Gras_1", "Gras_2", "Tuerkis_1", "Tuerkis_2", "Tuerkis_3", "Tuerkis_4", "Tuerkis_5"))
        # Violett-Töne 290–355° ab Sättigung 0,03 -> Zielfarbton 322°, Sättigung ×2, Helligkeit +0,03 (kräftiges Tod-Violett)
        $v = [PortraitQuant]::BoostGlow($img, 290, 355, 0.03, 322, 2.0, 0.03); $img.Dispose(); $img = $v
    }
}

# Verpixeln für gemalte Vorlagen: auf Pixelate x Pixelate verkleinern (Blöcke = Bildbreite / Pixelate).
# Standard: mit harten Kanten zurück auf volle Größe, dann wie gewohnt umrechnen (Dithering in voller Auflösung).
# -LowResDither: stattdessen in der kleinen Größe umrechnen und erst danach vergrößern (Dithering in Blockgröße).
$fullW = $img.Width; $fullH = $img.Height; $upscaleAfter = $false
# Glätten (für Vorlagen mit groben Pixelblöcken): auf Smooth x Smooth verkleinern und weich zurück vergrößern,
# damit die alten Blockkanten nicht als Treppen im neuen, feineren Raster stehen bleiben.
if ($Smooth -gt 0) {
    $s1 = [PortraitQuant]::Resize($img, $Smooth, $Smooth, [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic)
    $img.Dispose()
    $img = [PortraitQuant]::Resize($s1, $fullW, $fullH, [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic)
    $s1.Dispose()
}
if ($Sharpen -gt 0) {
    $sh = [PortraitQuant]::SharpenL($img, $SharpenSize, $Sharpen)
    $img.Dispose(); $img = $sh
}
if ($Pixelate -gt 0) {
    $small = [PortraitQuant]::Resize($img, $Pixelate, $Pixelate, [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic)
    $img.Dispose()
    if ($LowResDither) { $img = $small; $upscaleAfter = $true }
    else {
        $img = [PortraitQuant]::Resize($small, $fullW, $fullH, [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor)
        $small.Dispose()
    }
}

$usage = New-Object 'System.Collections.Generic.Dictionary[string,int]'
$result = [PortraitQuant]::QuantizeDetail($img, $Dithering, $usage)
if ($upscaleAfter) {
    $big = [PortraitQuant]::Resize($result, $fullW, $fullH, [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor)
    $result.Dispose(); $result = $big
    $k = [Math]::Pow($fullW / $Pixelate, 2)
    foreach ($key in @($usage.Keys)) { $usage[$key] = [int]($usage[$key] * $k) }
}
$outPath = Get-RepoPath $Output
$result.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)

$total = $result.Width * $result.Height
"{0} ({1}x{2}) – {3} Palettenfarben:" -f $outPath, $result.Width, $result.Height, $usage.Count
$usage.GetEnumerator() | Sort-Object Value -Descending | ForEach-Object { "  {0,-12} {1,5:0.0} %" -f $_.Key, (100 * $_.Value / $total) }
$result.Dispose(); $img.Dispose()
