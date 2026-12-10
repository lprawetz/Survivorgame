# Vehyr – Werdegang des Porträts

Übersicht aller Schritte: `00_Uebersicht.png`. Verwendet im Spiel wird **Schritt 03** (`Assets/Characters/Wind/Vehyr_portrait_pixel.png`).

| Nr. | Datei | Schritt | Ergebnis |
|---|---|---|---|
| 01 | `01_Original.jpg` | KI-Original, 1024 px, Pixel-Art mit ~7–8-px-Blöcken, ~26.000 Farben | Ausgangspunkt: silberweißes Haar, salbeigrauer Umhang, dunkle Haut, graublauer Sturmhimmel |
| 02 | `02_Standard_Tuerkis-Sprenkel.png` | Projekt-Standard ohne Anpassung | Farben nah am Original, aber Umhang/Felsen mit türkisgrünen Sprenkeln (Türkis 4 %, Gras_1 3 %) |
| **03** | **`03_Tuerkis-Gras-gesperrt_FINAL.png`** (+ `03_Vergleich.png`) | **Türkis_1–5 und Gras_1/2 gesperrt** | **✔ gewählt: Umhang gedecktes Grau-Oliv (Kühlgrau + Stein), keine Sprenkel; Türkis bleibt XP/Obelisk vorbehalten** |

## Einstellungen der finalen Fassung (03)

- Palette: `Assets/Palette/Survivorgame_Palette.gpl` (65 Farben), gesperrt: `Tuerkis_1`–`Tuerkis_5`, `Gras_1`, `Gras_2` → 34 Farben verwendet
- Hauptfarben: Kühlgrau (38 %), Wind (32 %, Haar und Licht), Neutral, Stein; Haut über Erde/Stein/Neutral statt Haut-Reihe
- Umrechnung: volle Auflösung (1024 px), eigenes Pixelraster der Vorlage beibehalten (gröber als Esmeralda, ähnlich Thalira), Floyd-Steinberg-Dithering in OKLab (serpentinenförmig, Stärke 0,8), Helligkeitsgewichtung 1,2

Neu erzeugen:

```powershell
.\Tools\PaletteTools\Convert-Portrait.ps1 -Source Assets/Characters/Wind/Vehyr_portrait.jpg -Output Assets/Characters/Wind/Vehyr_portrait_pixel.png -Preset Vehyr
```
