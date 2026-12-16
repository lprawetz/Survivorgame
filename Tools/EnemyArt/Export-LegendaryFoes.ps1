param(
    [string]$Out = "$PSScriptRoot\..\..\Assets\Characters\Enemies\Legendary",
    [string]$PreviewDir = "$PSScriptRoot\..\..\Docs\Gegner",
    [int]$Scale = 4
)
# Erzeugt die Sprites der Legendaeren Gegner (Dateiname = Gegner-Id aus LegendaryCatalog)
# und die Vorschau Docs/Gegner/Legendaere_Vorschau.png.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path @("$PSScriptRoot\Sculpt.cs", "$PSScriptRoot\LegendaryCreatures.cs") -ReferencedAssemblies System.Drawing
[Sculpt]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out, $PreviewDir | Out-Null
$Out = (Resolve-Path $Out).Path; $PreviewDir = (Resolve-Path $PreviewDir).Path

$names = [LegendaryCreatures].GetMethods() | Where-Object { $_.IsStatic -and $_.ReturnType -eq [System.Drawing.Bitmap] } |
         Sort-Object MetadataToken | ForEach-Object { $_.Name }
$sprites = @(); $labels = @()
foreach ($n in $names) {
    $bmp = [LegendaryCreatures]::$n.Invoke()
    $bmp.Save("$Out\$n.png", [System.Drawing.Imaging.ImageFormat]::Png)
    $sprites += $bmp; $labels += $n
    "{0,-16} {1}x{2}" -f $n, $bmp.Width, $bmp.Height
}
$sheet = [Sculpt]::Sheet($sprites, $labels, $Scale)
$sheet.Save("$PreviewDir\Legendaere_Vorschau.png", [System.Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose(); foreach ($b in $sprites) { $b.Dispose() }
"-> $Out"
