# PaletteTools

Hilfsskripte für die Spielpalette und das Umrechnen von Bildern. Sie gehören nicht zum Spiel:
`Survivorgame.csproj` schließt `Tools/**` vom Build aus, `Tools/.gdignore` hält Godot fern.

Ausführen aus dem Projektordner in **Windows PowerShell** (nutzt `System.Drawing`, keine Installation nötig).

## Bild auf die Palette umrechnen

```powershell
# Projekt-Standard: volle Auflösung, Floyd-Steinberg-Dithering 0.8, Helligkeitsgewichtung 1.2
.\Tools\PaletteTools\Convert-Portrait.ps1 -Source Assets/Characters/Fire/Esmeralda_portrait.jpg -Output Assets/Characters/Fire/Esmeralda_portrait_pixel.png

# Thaliras finale Fassung (Tiefblau + goldene Haut) – reproduziert die Spieldatei bitgenau
.\Tools\PaletteTools\Convert-Portrait.ps1 -Source Assets/Characters/Water/Thalira_portrait.jpg -Output Assets/Characters/Water/Thalira_portrait_pixel.png -Preset Thalira
```

Optionen: `-Dithering 0` (aus), `-LWeight`, `-Size 128` (vorher verkleinern), `-Palette`, `-Exclude "Kuehlgrau_1,Gras_1"` (Palettenfarben sperren).
Verpixeln/Schärfen (für gemalte Vorlagen): `-Pixelate 256` (4-px-Blöcke bei 1024 px), `-Smooth N` (vorher weichzeichnen),
`-Sharpen 0.8 -SharpenSize 256` (nur Helligkeit schärfen, keine Farbsäume), `-LowResDither` (im kleinen Raster dithern – wirkt oldschool).

Presets: `Thalira` (Tiefblau, goldene Haut), `Esmeralda` (Kühlgrau_1 + Gras_1 gesperrt, warmer Hintergrund),
`Rusk` (dunkle Farbstiche gesperrt, Lava → Bernstein, 4 px, geschärft), `Vehyr` (Türkis + Gras_1/2 gesperrt),
`Morvane` (Grün/Türkis gesperrt, Robe kräftig violett).
Die Ausgabe listet, welche Palettenfarben wie oft verwendet werden.

Neue Charakter-Anpassungen (Umfärben, Haut) als weiteres `-Preset` in `Convert-Portrait.ps1` ergänzen;
die Bausteine (`RecolorTarget`, `Skin…`-Parameter) liegen in `PortraitQuant.cs`.

## Palette neu erzeugen

```powershell
.\Tools\PaletteTools\New-Palette.ps1 -OutDir Docs/PaletteTest   # Testausgabe
.\Tools\PaletteTools\New-Palette.ps1                             # überschreibt Assets/Palette
```

Die Farbreihen (Helligkeit, Sättigung, Farbton in OKLCH) stehen in `PaletteGenerator.cs` → `Build()`.
Das Skript meldet zu ähnliche Farben und knappe Abstände bei Rot-Grün-Schwäche und erzeugt eine Vorschau
mit Testszene (Farbe, Graustufen, Deuteranopie) und umgerechneten Gras-/Wald-Tiles.

## Dateien

| Datei | Inhalt |
|---|---|
| `PaletteGenerator.cs` | Farbreihen der Palette, OKLab/OKLCH-Umrechnung, Prüfungen, Vorschau |
| `PortraitQuant.cs` | Umrechnen (mit/ohne Dithering), Umfärben auf Zielfarbton, Hautanpassung |
| `Convert-Portrait.ps1` | Aufruf für einzelne Bilder inkl. Presets |
| `New-Palette.ps1` | Aufruf für die Palette |
