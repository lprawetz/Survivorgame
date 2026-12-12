<#
.SYNOPSIS
  Rechnet einen Sprite mit transparentem Hintergrund auf die Spielpalette um (ohne Dithering, Umriss außen).

.EXAMPLE
  .\Tools\PaletteTools\Convert-Sprite.ps1 -Source Assets/Characters/Boss/Skarnyx_draft.png -Output Assets/Characters/Boss/Skarnyx_sprite.png -Preset Skarnyx
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Output,
    [ValidateSet("Keine", "Skarnyx")][string]$Preset = "Keine",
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
        # Kein Gefahr_4 (Signalrot), keine Tod-Reihe (Morvaine). Siehe Docs/Werdegang/Skarnyx/README.md
        if ($Allow.Count -eq 0) { $Allow = @("Neutral_1-6", "Kuehlgrau_1-3", "Wind_1-4", "Bernstein_3-5", "Gefahr_1", "Erde_1") }
        if ($Map.Count -eq 0) { $Map = @("EBDF9E=Tuerkis_4", "C2B391=Tuerkis_3") }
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
