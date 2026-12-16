param(
    [string]$Out = "$PSScriptRoot\..\..\Assets\Characters\Enemies\Undead",
    [string]$PreviewDir = "$PSScriptRoot\..\..\Docs\Gegner",
    [int]$Scale = 3
)
# Erzeugt die Untoten der Heldengraeber als Animationsstreifen (alle Bilder nebeneinander):
#   <Name>.png  Streifen, Bildbreite = Hoehe des Bildes
# und die Vorschau Docs/Gegner/Untote_Vorschau.png (jedes Bild einzeln).
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path @("$PSScriptRoot\Sculpt.cs", "$PSScriptRoot\UndeadCreatures.cs") -ReferencedAssemblies System.Drawing
[Sculpt]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out, $PreviewDir | Out-Null
$Out = (Resolve-Path $Out).Path; $PreviewDir = (Resolve-Path $PreviewDir).Path

$sprites = @(); $labels = @()
foreach ($n in "Grabschlurfer", "Gerippe", "Kryptalord") {
    $count = [UndeadCreatures]::Frames($n)
    $frames = @(); for ($f = 0; $f -lt $count; $f++) { $frames += [UndeadCreatures]::$n.Invoke($f) }
    $w = $frames[0].Width; $h = $frames[0].Height
    $strip = New-Object System.Drawing.Bitmap ($w * $count), $h
    $g = [System.Drawing.Graphics]::FromImage($strip)
    for ($f = 0; $f -lt $count; $f++) { $g.DrawImageUnscaled($frames[$f], $f * $w, 0) }
    $g.Dispose()
    $strip.Save("$Out\$n.png", [System.Drawing.Imaging.ImageFormat]::Png); $strip.Dispose()
    for ($f = 0; $f -lt $count; $f++) { $sprites += $frames[$f]; $labels += "$n $f" }
    "{0,-14} {1} Bilder {2}x{3}" -f $n, $count, $w, $h
}
$sheet = [Sculpt]::Sheet($sprites, $labels, $Scale)
$sheet.Save("$PreviewDir\Untote_Vorschau.png", [System.Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose(); foreach ($b in $sprites) { $b.Dispose() }
"-> $Out"
