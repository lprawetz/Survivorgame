# Rusk – Werdegang des Porträts

Übersicht der wichtigsten Schritte: `00_Uebersicht.png`. Verwendet im Spiel wird **Schritt 13** (`Assets/Characters/Earth/Rusk_portrait_pixel.png`).

| Nr. | Datei | Schritt | Ergebnis |
|---|---|---|---|
| 01 | `01_Original.jpg` | KI-Original, 1024 px, gemalt (keine Pixelblöcke), ~20.000 Farben | Ausgangspunkt: olivgraue Steinhaut, orange Lavarisse; 75 % des Bildes warmes Fast-Schwarz |
| 02 | `02_Standard_blaugruen.png` | Projekt-Standard ohne Anpassung | Hintergrund blaugrün (Kühlgrau_1 + Gras_1), Schatten violett/weinrot |
| 03 | `03_Sperre_pflaume.png` | Kühlgrau_1, Gras_1, Gefahr_1 gesperrt | Hälfte des Bildes auf Neutral_1 → alles pflaumenlila |
| 04 | `04_Testpalette_Neutral1-warm.png` | Testpalette: Neutral_1 neutral statt Pflaume | neutral, aber grau und flau |
| 05 | `05_Testpalette_plus-Dunkelbraun.png` (+ `05_Vergleich.png`) | Testpalette mit zusätzlichem Dunkelbraun | am nächsten am Original → **Palette um Farbe 65 „Tiefbraun_1“ erweitert** |
| 06 | `06_Tiefbraun-dunkel_Sperre.png` | Tiefbraun auf L 0,22 (#221810) abgedunkelt | Lilastich in den tiefsten Schatten weg (bei L 0,26 blieb er) |
| 07 | `07_Tiefbraun_Lava-Bernstein.png` | Lavarisse vor der Umrechnung Richtung Bernstein gedreht, gesättigt, aufgehellt | Risse leuchten orange; schwache Risse im Schatten wurden erst bei Schwelle C 0,04 erfasst |
| 08 | `08_wie07_ohne-Erde1.png` (+ `08_Vergleich.png`, `08_Detail_Risse.png`) | wie 07, zusätzlich Erde_1 gesperrt | schlechter: oberer Riss fleckig rot (Gefahr_2) – verworfen |
| 09–11 | `09_Pixel-4px.png`, `10_Pixel-5px.png`, `11_Pixel-8px.png` | verpixelt (Raster 256 / 192 / 128) für denselben Pixelgrad wie Esmeralda (≈4 px) bzw. Thalira (≈8 px) | 4 px gewählt (wie Esmeralda) |
| 12 | `12_Pixel-8px_Dithering-im-Raster.png` (+ `12_Vergleich_Pixelgrad.png`) | im kleinen Raster gedithert, dann vergrößert | zu grob/rauschig (Oldschool-Look) – verworfen |
| **13** | **`13_Pixel-4px_geschaerft-fein-0.8_FINAL.png`** | **4 px, Helligkeit fein nachgeschärft (0,8)** | **✔ gewählt: klarere Risse und Kanten, wirkt natürlich** |
| 14 | `14_Pixel-4px_geschaerft-grob-1.2.png` | stärker geschärft (1,2, gröberes Raster) | Lichthöfe an Kanten, grüner Pixel im Auge |
| 15 | `15_Pixel-4px_geschaerft-0.8_Dithering-0.5.png` (+ `15_Vergleich_Schaerfe.png`) | wie 13, Dithering 0,5 | ruhiger, aber flacher |

## Einstellungen der finalen Fassung (13)

- Palette: `Assets/Palette/Survivorgame_Palette.gpl` (65 Farben), gesperrt: `Kuehlgrau_1`, `Gras_1`, `Gefahr_1` → 41 Farben verwendet, über die Hälfte Tiefbraun_1
- Lavarisse (`BoostGlow`): Farbtöne 25–85°, ab Sättigung 0,04 → Zielfarbton 65° (Bernstein), Sättigung ×2, Helligkeit +0,18
- Verpixeln: Raster 256 (4-px-Blöcke), mit harten Kanten zurück auf 1024 px
- Schärfen: nur Helligkeit (OKLab-L), Stärke 0,8 gegen eine über 256 px weichgezeichnete Fassung – keine Farbsäume
- Umrechnung: Floyd-Steinberg-Dithering in OKLab (serpentinenförmig, Stärke 0,8), Helligkeitsgewichtung 1,2

Neu erzeugen:

```powershell
.\Tools\PaletteTools\Convert-Portrait.ps1 -Source Assets/Characters/Earth/Rusk_portrait.jpg -Output Assets/Characters/Earth/Rusk_portrait_pixel.png -Preset Rusk
```
