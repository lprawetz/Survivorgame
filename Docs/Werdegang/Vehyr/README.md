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

## Sprite (96×96)

Vorlage: `Assets/Characters/Wind/Vehyr_draft.png` (KI-Sprite), im Spiel: `Assets/Characters/Wind/Vehyr_sprite.png`.
Vergleich `04_Sprite_Vergleich.png`: links die Vorlage, Mitte die **gewählte Fassung**, rechts die verworfene Fassung ohne Stein.

- Erlaubt: Neutral_1–2, Neutral_7, Kühlgrau_1–3, Stein_1–3, Wind_1–4, Erde_1–4, Bernstein_1–2, Tiefbraun_1 (17 Farben verwendet)
- Neutral_3–6 gesperrt: Sie färbten Schal und Haar violett.
- Stein bleibt erlaubt: Ohne Stein werden die Mittelgraus des Umhangs zu rostigen Erde-Flecken. Mit Stein wird der Umhang Grau-Oliv wie im Porträt.
- Türkis gesperrt (XP/Obelisk).

```powershell
.\Tools\PaletteTools\Convert-Sprite.ps1 -Source Assets/Characters/Wind/Vehyr_draft.png -Output Assets/Characters/Wind/Vehyr_sprite.png -Preset Vehyr
```

### Animation

`Assets/Characters/Wind/Vehyr_sprite_anim.png` (12 Bilder, gleiche Aufteilung wie bei Rusk: Stand 0–3, Laufen 4–9, Treffer 10–11),
Vorschau: `Docs/Animationen/Vehyr_sprite_anim_vorschau.png`. Normaler Stil mit Schritten (er hat sichtbare Stiefel).

```powershell
.\Tools\WorldArt\New-SpriteAnim.ps1 -Sprite Assets\Characters\Wind\Vehyr_sprite.png
```
