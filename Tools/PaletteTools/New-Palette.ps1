<#
.SYNOPSIS
  Erzeugt die Spielpalette (65 Farben) neu (OKLCH-Farbreihen in PaletteGenerator.cs) samt Vorschau.

  Schreibt Survivorgame_Palette.{hex,gpl,png} und Survivorgame_Palette_Preview.png in -OutDir
  und gibt Prüfhinweise aus (zu ähnliche Farben, knappe Abstände bei Rot-Grün-Schwäche).
  Achtung: Mit dem Standard-OutDir wird die aktuelle Palette überschrieben.

.EXAMPLE
  .\Tools\PaletteTools\New-Palette.ps1 -OutDir Docs/PaletteTest
#>
param(
    [string]$OutDir = "Assets/Palette",
    [double]$Saturation = 1.0,  # Sättigungsfaktor (1.0 = aktuelle Palette, Gefahr-Rot bleibt immer maximal)
    [string]$Title = "Survivorgame Palette"
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "../..")
$out = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
New-Item -ItemType Directory -Force $out | Out-Null

if (-not ("PaletteGenerator" -as [type])) {
    Add-Type -TypeDefinition (Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot "PaletteGenerator.cs")) -ReferencedAssemblies System.Drawing
}
[PaletteGenerator]::Run($out, (Join-Path $out "Survivorgame_Palette_Preview.png"), $Saturation, $Title, (Join-Path $root "Assets/World/Tiles"))
