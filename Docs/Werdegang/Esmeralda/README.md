# Esmeralda – Werdegang des Porträts

Übersicht aller Schritte: `00_Uebersicht.png`. Verwendet im Spiel wird **Schritt 03** (`Assets/Characters/Fire/Esmeralda_portrait_pixel.png`).

| Nr. | Datei | Schritt | Ergebnis |
|---|---|---|---|
| 01 | `01_Original.jpg` | KI-Original, 1024 px, ~110.000 Farben | Ausgangspunkt: rotes Haar und Kleid, Gold, Flamme, warmer dunkler Hintergrund |
| 02 | `02_Standard_Dithering.png` (+ `02_Vergleich.png`) | Projekt-Standard ohne Anpassung: volle Auflösung, Floyd-Steinberg 0,8, Helligkeitsgewichtung 1,2 | Figur gut getroffen, Hintergrund aber zu 19 % Kühlgrau_1 → bläulich-violett |
| **03** | **`03_Warm_ohne-Sperre_FINAL.png`** | **Kühlgrau_1 und Gras_1 gesperrt (ohne Gras_1-Sperre rutschte der Hintergrund zu 9 % ins dunkle Grün)** | **✔ gewählt: warmer Hintergrund (Neutral_1, Stein_1, Erde_1), rote Flamme mit grellroten Glutpunkten** |
| 04 | `04_Warm_mit-Rot-Sperre.png` (+ `04_Vergleich.png`, `04_Detail_Flamme.png`) | wie 03, zusätzlich Gefahr_4 und Gefahr_5 gesperrt | Flamme orange-goldener; Haare und Kleid praktisch unverändert |
| 05 | `05_Palette65_Tiefbraun.png` (+ `05_Vergleich.png`) | wie 03, aber mit der 65er-Palette (Tiefbraun_1 erlaubt) | Hintergrund warm-braun, näher am Original – Nutzer bevorzugt trotzdem 03 |

## Einstellungen der finalen Fassung (03)

- Palette: `Assets/Palette/Survivorgame_Palette.gpl`, gesperrt: `Kuehlgrau_1`, `Gras_1` und `Tiefbraun_1` (Farbe 65, kam später; so bleibt 03 bitgenau) → 53 Farben verwendet
- Umrechnung: volle Auflösung (1024 px), Floyd-Steinberg-Dithering in OKLab (serpentinenförmig, Stärke 0,8), Helligkeitsgewichtung 1,2
- Kein Umfärben, keine Hautanpassung
- Hinweis: Das Porträt nutzt das Signalrot `Gefahr_4` (Flamme, Haarspitzen) – bewusst so entschieden.

Neu erzeugen:

```powershell
.\Tools\PaletteTools\Convert-Portrait.ps1 -Source Assets/Characters/Fire/Esmeralda_portrait.jpg -Output Assets/Characters/Fire/Esmeralda_portrait_pixel.png -Preset Esmeralda
```
