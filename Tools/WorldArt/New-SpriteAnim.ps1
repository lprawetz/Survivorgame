param(
    [string]$Sprite = "$PSScriptRoot\..\..\Assets\Characters\Earth\Rusk_sprite.png",
    [string]$PreviewDir = "$PSScriptRoot\..\..\Docs\Animationen"
)
# Erzeugt <Name>_anim.png (Spritesheet: Stand 4, Laufen 6, Treffer 2) neben dem Sprite
# und eine 4x vergrößerte Vorschau in Docs/Animationen.
$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot\SpriteAnim.cs" -ReferencedAssemblies System.Drawing
$Sprite = (Resolve-Path $Sprite).Path
New-Item -ItemType Directory -Force $PreviewDir | Out-Null
$src = New-Object System.Drawing.Bitmap($Sprite)
$info = $null
$sheet = [SpriteAnim]::Build($src, [ref]$info)
$out = [System.IO.Path]::ChangeExtension($Sprite, $null).TrimEnd('.') + "_anim.png"
$sheet.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$name = [System.IO.Path]::GetFileNameWithoutExtension($Sprite)
$prev = [SpriteAnim]::Preview($sheet, $src.Width, 4)
$prev.Save((Join-Path (Resolve-Path $PreviewDir).Path "${name}_anim_vorschau.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$src.Dispose(); $sheet.Dispose(); $prev.Dispose()
$info
"-> $out"
