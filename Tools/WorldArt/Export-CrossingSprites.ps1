param([string]$Out = "$PSScriptRoot\..\..\Assets\World\Crossings")
# Exportiert die Übergänge der Wege (CrossingGen.cs): Flussbrücke, behelfsmäßige Steinbrücke, Trittsteine.
#   <Name>.png, crossings.json (Format wie village.json)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
Add-Type -Path @("$PSScriptRoot\SceneGen.cs", "$PSScriptRoot\BiomeGen.cs", "$PSScriptRoot\VillageGen.cs", "$PSScriptRoot\PlaceGen.cs", "$PSScriptRoot\ForgeGen.cs", "$PSScriptRoot\CrossingGen.cs") -ReferencedAssemblies System.Drawing
[SceneGen]::LoadPalette("$root\Assets\Palette\Survivorgame_Palette.gpl")
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$entries = New-Object System.Collections.ArrayList
function Save-Obj($name, $sprite) {
    $bmp = [SceneGen]::SpriteToBitmap($sprite)
    $bmp.Save("$Out\$name.png", [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $sh = if ($sprite.ShadowMask -eq $null) { $null } else { [SceneGen]::ShadowToBitmap($sprite) }
    if ($sh -ne $null) { $sh.Save("$Out\${name}_shadow.png", [System.Drawing.Imaging.ImageFormat]::Png); $sh.Dispose() }
    [void]$entries.Add([ordered]@{
        name = $name; kind = "crossing"; w = $sprite.W; h = $sprite.H
        baseX = $sprite.BaseX; baseY = $sprite.BaseY
        shadow = ($sh -ne $null); shX = $sprite.ShX; shY = $sprite.ShY
    })
    "{0,-12} {1}x{2}" -f $name, $sprite.W, $sprite.H
}
foreach ($v in 1, 2) {
    Save-Obj "Bridge_H$v" ([SceneGen]::BridgePiece($false, 900 + $v))
    Save-Obj "Bridge_V$v" ([SceneGen]::BridgePiece($true, 910 + $v))
}
Save-Obj "Bridge_Post" ([SceneGen]::BridgePost(920))
foreach ($v in 1, 2, 3) {
    Save-Obj "Rough_H$v" ([SceneGen]::RoughPiece($false, 930 + $v))
    Save-Obj "Rough_V$v" ([SceneGen]::RoughPiece($true, 940 + $v))
}
foreach ($v in 1, 2, 3, 4) { Save-Obj "Stone_$v" ([SceneGen]::SteppingStone(950 + $v)) }
[System.IO.File]::WriteAllText("$Out\crossings.json", (ConvertTo-Json -InputObject @($entries) -Depth 3), (New-Object System.Text.UTF8Encoding($false)))
"-> $Out  (" + $entries.Count + " Objekte)"
