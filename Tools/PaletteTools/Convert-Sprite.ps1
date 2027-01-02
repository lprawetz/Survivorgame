<#
.SYNOPSIS
  Rechnet einen Sprite mit transparentem Hintergrund auf die Spielpalette um (ohne Dithering, Umriss außen).

.EXAMPLE
  .\Tools\PaletteTools\Convert-Sprite.ps1 -Source Assets/Characters/Boss/Skarnyx_draft.png -Output Assets/Characters/Boss/Skarnyx_sprite.png -Preset Skarnyx
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Output,
    [ValidateSet("Keine", "Skarnyx", "Vehyr", "Morvaine")][string]$Preset = "Keine",
    [string[]]$Allow = @(),      # erlaubte Farben/Reihen, z. B. -Allow "Kuehlgrau_1-3,Wind,Neutral_1"
    [double]$LWeight = 1.2,      # Gewichtung der Helligkeit beim Farbabgleich
    [int]$AlphaCut = 128,        # ab diesem Alpha gehört ein Pixel zur Figur
    [double]$CleanDist = 0.12,   # Einzelpixel nur zwischen ähnlichen Stufen ersetzen (OKLab-Abstand)
    [string]$Outline = "Neutral_1", # "" = keinen Umriss setzen
    [double]$OutlineSkipL = 0.06,   # Randpixel, die höchstens so viel heller als der Umriss sind, gelten schon als Umriss
    [string[]]$Map = @(),        # feste Zuordnung Quellfarbe=Palettenfarbe, z. B. -Map "EBDF9E=Tuerkis_4"
    [string]$Palette = "Assets/Palette/Survivorgame_Palette.gpl"
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "../..")
function Get-RepoPath($p) { if ([IO.Path]::IsPathRooted($p)) { $p } else { Join-Path $root $p } }

Add-Type -AssemblyName System.Drawing
if (-not ("SpriteQuant" -as [type])) {
    Add-Type -TypeDefinition (Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot "SpriteQuant.cs")) -ReferencedAssemblies System.Drawing
}

switch ($Preset) {
    "Skarnyx" {
        # Gewitterwolke: Körper Kühlgrau, Flughaut Neutral (mit bräunlichem Neutral_5, vom Nutzer gewählt), Bauch/Licht Wind,
        # Augen Bernstein. Die Risse in Flügeln und Kamm werden türkis (Nutzerwunsch), nur über -Map, nicht im Abgleich.
        # Kein Gefahr_4 (Signalrot), keine Tod-Reihe (Morvaine). Siehe Docs/Palette_pro_Charakter.md (Umrechnung je Figur)
        if ($Allow.Count -eq 0) { $Allow = @("Neutral_1-6", "Kuehlgrau_1-3", "Wind_1-4", "Bernstein_3-5", "Gefahr_1", "Erde_1") }
        if ($Map.Count -eq 0) { $Map = @("EBDF9E=Tuerkis_4", "C2B391=Tuerkis_3") }
    }
    "Vehyr" {
        # Wie das Porträt: Umhang Grau-Oliv (Kühlgrau + Stein), Haar/Wind Wind_1-4, Haut Erde. Neutral_3-6 gesperrt (wirken violett
        # auf Schal und Haar), Türkis gesperrt (XP/Obelisk). Ohne Stein werden die Mittelgraus rostig (Erde). Siehe Docs/Palette_pro_Charakter.md (Umrechnung je Figur)
        if ($Allow.Count -eq 0) { $Allow = @("Neutral_1-2", "Neutral_7", "Kuehlgrau_1-3", "Stein_1-3", "Wind_1-4", "Erde_1-4", "Bernstein_1-2", "Tiefbraun_1") }
    }
    "Morvaine" {
        # Wie das Porträt: Umhang Kühlgrau/Neutral_1, Robe tiefes Violett (Tod), Gesicht/Hände Wind, Gürtel Erde.
        # Die Robe der Vorlage ist gedecktes Lavendel und fiele im Abgleich auf Kühlgrau. Deshalb werden ihre Farben
        # nach Helligkeit fest zugeordnet: dunkel Tod_1, Mitte Neutral_2/Tod_2, Licht Tod_3. Türkis/Gras gesperrt.
        # Siehe Docs/Palette_pro_Charakter.md (Umrechnung je Figur)
        if ($Allow.Count -eq 0) { $Allow = @("Neutral_1-2", "Kuehlgrau_1-3", "Wind_1-4", "Tod_1-6", "Gefahr_1", "Erde_1-2", "Tiefbraun_1") }
        if ($Map.Count -eq 0) {
            $robe = [ordered]@{
                "Tod_1"     = "16122D,1A1534,1E1839,1F1840,1F1B37,211B3E"
                "Neutral_2" = "25203D,261E45,2A2247,31284C,322A51"
                "Tod_2"     = "362D55,383152,3D3456,3E365B,443E5A,483C66,4C416A,4F446D"
                "Tod_3"     = "554B73,594D75,5C4F79"
                "Tod_4"     = "7172B5"
            }
            $Map = @(foreach ($t in $robe.Keys) { $robe[$t] -split ',' | ForEach-Object { "$_=$t" } })
        }
    }
}
$Allow = @($Allow | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })

[SpriteQuant]::LoadPalette((Get-RepoPath $Palette), [string[]]$Allow)
foreach ($m in @($Map | ForEach-Object { $_ -split ',' } | Where-Object { $_ })) { $kv = $m.Trim() -split '='; [SpriteQuant]::AddOverride($kv[0], $kv[1]) }
$img = New-Object System.Drawing.Bitmap (Get-RepoPath $Source)
$usage = New-Object 'System.Collections.Generic.Dictionary[string,int]'
$outName = if ($Outline) { $Outline } else { $null }
$result = [SpriteQuant]::Convert($img, $LWeight, $AlphaCut, $CleanDist, $outName, $OutlineSkipL, $usage)
$outPath = Get-RepoPath $Output
$result.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)

$total = 0; foreach ($v in $usage.Values) { $total += $v }
"{0} ({1}x{2}) – {3} Palettenfarben (Anteil an der Figur):" -f $outPath, $result.Width, $result.Height, $usage.Count
$usage.GetEnumerator() | Sort-Object Value -Descending | ForEach-Object { "  {0,-13} {1,5:0.0} %" -f $_.Key, (100 * $_.Value / $total) }
$result.Dispose(); $img.Dispose()
