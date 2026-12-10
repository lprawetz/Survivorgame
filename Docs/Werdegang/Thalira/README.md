# Thalira – Werdegang des Porträts

Übersicht aller Schritte: `00_Uebersicht.png`. Verwendet im Spiel wird **Schritt 11** (`Assets/Characters/Water/Thalira_portrait_pixel.png`).

| Nr. | Datei | Schritt | Ergebnis |
|---|---|---|---|
| 01 | `01_Original.jpg` | KI-Original, 1024 px, ~37.000 Farben | Ausgangspunkt: Türkis/Petrol, helle Haut |
| 02 | `02_Tuerkis_128px_Palette-Stein-warm.png` | 128 px, direkt umgerechnet; Palette mit Wind = Mint, noch ohne Kühlgrau | Wasser leuchtend türkis, Haar mintgrün (aus der Übersicht ausgeschnitten) |
| 03 | `03_Tuerkis_128px_Palette-final.png` | wie 02, finale Palette (Wind Silberblau + Kühlgrau) | Türkis bleibt, Hintergrund teils graublau |
| 04 | `04_Tiefblau-mild_128px.png` | Türkis +55° gedreht, Sättigung ×1,8 | helles Seeblau; erste Versuche waren fleckig (nicht erhalten) |
| 05 | `05_Tiefblau-kraeftig_128px.png` | +62°, abgedunkelt, Sättigung ×2,3 | tiefes Blau, aber 128 px kostet Details |
| 06 | `06_Tiefblau_1024px_ohne-Dithering.png` | volle Auflösung, Helligkeit 1,5× gewichtet | Details wie im Original, klares Blau |
| 07 | `07_Tiefblau_1024px_Dithering-lila.png` | wie 06 + Floyd-Steinberg-Dithering | weichere Übergänge, aber Lila-Stich (Drehung schoss über Blau hinaus) |
| 08 | `08_Zielfarbton_1024px_ohne-Dithering.png` | fester Zielfarbton 255° (Lichter 245°), Haut ×3,5 | Vergleichsfassung ohne Dithering |
| 09 | `09_Zielfarbton_Dithering_Haut-orange.png` | wie 08 + Dithering | Blau stimmt, Wangen werden orange (aus Vergleich ausgeschnitten) |
| 10 | `10_Zielfarbton_Dithering_Haut-gedeckelt.png` | Hautsättigung gedeckelt, Wangenrot geschont | helle, pfirsichfarbene Haut |
| **11** | **`11_Haut-mittel_FINAL.png`** | **Haut dunkler/wärmer (mittel), blasse Hautstellen per Umgebung erkannt, Glanzlichter gedämpft** | **✔ gewählt: goldener Teint, Tiefblau, Dithering** |
| 12 | `12_Haut-kraeftig.png` | wie 11, Haut deutlich dunkler | bronzefarbener Teint |
| 13 | `13_Haut-mittel_leicht-angeglichen.png` | wie 11, Hauthelligkeit leicht angeglichen | gleichmäßiger, Stirn integriert |
| 14 | `14_Haut-mittel_stark-angeglichen.png` | wie 11, stark angeglichen | sehr einheitlich, etwas flach |

## Einstellungen der finalen Fassung (11)

- Palette: `Assets/Palette/Survivorgame_Palette.gpl` (64 Farben)
- Umfärben (OKLCH): Farbtöne 150–240° → Zielfarbton 255° (dunkel) bzw. 245° (hell); Abdunkeln 0,16; Sättigung ×2,3 (dunkel) / ×1,3 (hell)
- Haut: Farbtöne −15–90°, Zielfarbton 55°, Sättigung ×7 (gedeckelt bei 0,065), Abdunkeln 0,08, Glanzlicht-Dämpfung 0,5; blasse Pixel zählen als Haut, wenn ihre Umgebung (Radius 28 px) überwiegend Haut ist
- Umrechnung: volle Auflösung (1024 px), Floyd-Steinberg-Dithering in OKLab (serpentinenförmig, Stärke 0,8), Helligkeitsgewichtung 1,2

## Spätere Versuche: Pixelgrad an Esmeralda angleichen (verworfen)

Ziel war Esmeraldas feineres 4-px-Raster. Thaliras Original besteht aber schon aus ~8-px-Blöcken; feinere Details lassen sich nicht zurückholen. Entscheidung: **Schritt 11 bleibt**, mit dem gröberen Pixelstil.

| Nr. | Datei | Schritt | Ergebnis |
|---|---|---|---|
| 15 | `15_Pixel-4px_ohne-Glaetten.png` | 4-px-Raster | Raster passt, die groben 8-px-Treppen bleiben |
| 16 | `16_Pixel-4px_geglaettet.png` | vorher geglättet | weich, verschwommen |
| 17 | `17_Pixel-4px_geschaerft_Orange-Saeume.png` (+ `17_Vergleich_Pixelgrad.png`) | geglättet + RGB-Schärfen | orange Säume an den Kanten |
| 18–21 | `18_…` bis `21_…` (+ `21_Vergleich_Schaerfe.png`) | nur Helligkeit geschärft, teils mit schwächerem Dithering / vorher geglättet | schärfer, ohne Säume – aber die groben Formen der Vorlage bleiben |

Hinweis: Die Palette hat inzwischen 65 Farben (Tiefbraun_1). Das Preset `Thalira` sperrt diese Farbe, damit Schritt 11 bitgenau reproduzierbar bleibt.
