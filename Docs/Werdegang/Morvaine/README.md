# Morvaine – Werdegang des Porträts

Übersicht aller Schritte: `00_Uebersicht.png`. Verwendet im Spiel wird **Schritt 05** (`Assets/Characters/Death/Morvaine_portrait_pixel.png`).

| Nr. | Datei | Schritt | Ergebnis |
|---|---|---|---|
| 01 | `01_Original.jpg` | KI-Original, 1024 px, Pixel-Art mit eigenem Raster, ~36.000 Farben | Ausgangspunkt: gedeckt blauviolette Robe, bleiches Gesicht, nächtlicher Friedhof, violette Flammen |
| 02 | `02_Standard.png` (+ `02_Vergleich.png`) | Projekt-Standard ohne Anpassung | nah am Original, aber grünliche Sprenkel im Hintergrund (Gras_1 6,7 %, etwas Türkis) |
| 03 | `03_Gruen-Tuerkis-gesperrt.png` | Gras_1/2 und Türkis_1–5 gesperrt | Hintergrund sauber über Kühlgrau, Robe gedeckt – am nächsten am Original |
| 04 | `04_Violett-x1.5.png` | wie 03, Violett der Robe ×1,5 Richtung Tod-Reihe | violetter, leicht magenta |
| **05** | **`05_Violett-x2_FINAL.png`** (+ `05_Vergleich.png`) | **wie 03, Violett ×2, etwas aufgehellt** | **✔ gewählt: kräftiges Tod-Violett, verbindet Morvaine deutlich mit ihrem Element** |

## Einstellungen der finalen Fassung (05)

- Palette: `Assets/Palette/Survivorgame_Palette.gpl` (65 Farben), gesperrt: `Gras_1`, `Gras_2`, `Tuerkis_1`–`Tuerkis_5`
- Violett verstärken (`BoostGlow`): Farbtöne 290–355°, ab Sättigung 0,03 → Zielfarbton 322°, Sättigung ×2, Helligkeit +0,03
- Umrechnung: volle Auflösung (1024 px), eigenes Pixelraster der Vorlage beibehalten, Floyd-Steinberg-Dithering in OKLab (serpentinenförmig, Stärke 0,8), Helligkeitsgewichtung 1,2

Neu erzeugen:

```powershell
.\Tools\PaletteTools\Convert-Portrait.ps1 -Source Assets/Characters/Death/Morvaine_portrait.jpg -Output Assets/Characters/Death/Morvaine_portrait_pixel.png -Preset Morvaine
```
