param(
    [string]$Out = "$PSScriptRoot\..\..\Assets\Characters\Enemies",
    [string]$PreviewDir = "$PSScriptRoot\..\..\Docs\Gegner",
    [string[]]$Only = @(),
    [int]$Scale = 4,
    [string]$PreviewName = 'Gegner_Vorschau'
)
# Erzeugt die vorlaeufigen Gegner-Sprites (Palettenfarben, Umriss Neutral_1, ohne Dithering)
# und eine vergroesserte Vorschau (Standard: Docs/Gegner/Gegner_Vorschau.png, 4x).
#   -Only Moosmutter,Blutpfahl   nur diese Wesen
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path @("$PSScriptRoot\Sculpt.cs", "$PSScriptRoot\Creatures.cs") -ReferencedAssemblies System.Drawing
[Sculpt]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out, $PreviewDir | Out-Null
$Out = (Resolve-Path $Out).Path; $PreviewDir = (Resolve-Path $PreviewDir).Path

$names = [Creatures].GetMethods() | Where-Object { $_.IsStatic -and $_.ReturnType -eq [System.Drawing.Bitmap] -and $_.GetParameters().Count -eq 0 } |
         Sort-Object MetadataToken | ForEach-Object { $_.Name }
if ($Only.Count -gt 0) { $names = $names | Where-Object { $Only -contains $_ } }

$sprites = @(); $labels = @()
foreach ($n in $names) {
    $bmp = [Creatures]::$n.Invoke()
    $bmp.Save("$Out\$n.png", [System.Drawing.Imaging.ImageFormat]::Png)
    $sprites += $bmp; $labels += $n
    "{0,-16} {1}x{2}" -f $n, $bmp.Width, $bmp.Height
}
$sheet = [Sculpt]::Sheet($sprites, $labels, $Scale)
$sheet.Save("$PreviewDir\$PreviewName.png", [System.Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose(); foreach ($b in $sprites) { $b.Dispose() }
"-> $Out"
