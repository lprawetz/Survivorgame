param(
    [string]$Out = "$PSScriptRoot\..\..\Assets\Characters\Enemies\Biome",
    [string]$PreviewDir = "$PSScriptRoot\..\..\Docs\Gegner",
    [int]$Scale = 4
)
# Erzeugt die Sprites der Grundgegner je Biom (Dateiname = Szene unter Scenes/World/Enemies/Biome)
# und die Vorschau Docs/Gegner/Biom_Vorschau.png.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path @("$PSScriptRoot\Sculpt.cs", "$PSScriptRoot\BiomeCreatures.cs") -ReferencedAssemblies System.Drawing
[Sculpt]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out, $PreviewDir | Out-Null
$Out = (Resolve-Path $Out).Path; $PreviewDir = (Resolve-Path $PreviewDir).Path

$names = [BiomeCreatures].GetMethods() | Where-Object { $_.IsStatic -and $_.ReturnType -eq [System.Drawing.Bitmap] } |
         Sort-Object MetadataToken | ForEach-Object { $_.Name }
$sprites = @(); $labels = @()
foreach ($n in $names) {
    $bmp = [BiomeCreatures]::$n.Invoke()
    $bmp.Save("$Out\$n.png", [System.Drawing.Imaging.ImageFormat]::Png)
    $sprites += $bmp; $labels += $n
    "{0,-16} {1}x{2}" -f $n, $bmp.Width, $bmp.Height
}
$sheet = [Sculpt]::Sheet($sprites, $labels, $Scale)
$sheet.Save("$PreviewDir\Biom_Vorschau.png", [System.Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose(); foreach ($b in $sprites) { $b.Dispose() }
"-> $Out"
