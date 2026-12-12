# Skarnyx, die Gewitterschwinge – Idle-Sprite (von vorne)

Boss, 192×192 px. Das ist doppelt so groß wie die Charaktere, bei gleicher Pixelgröße.
Die Vorlage wurde mit Retro Diffusion erzeugt und dann mit `Tools/PaletteTools/Convert-Sprite.ps1 -Preset Skarnyx` umgerechnet.
Die Umrechnung arbeitet ohne Dithering und setzt den Umriss außen.

Farbplan: Körper Kühlgrau, Flughaut Neutral (bis zum bräunlichen Neutral_5), Bauch und Lichter Wind, Augen Bernstein, Risse und Blitze Türkis.
Gesperrt sind Gefahr_4 (Signalrot) und die Tod-Reihe (Morvaine).

| Datei | Was |
|---|---|
| `00_Uebersicht.png` | Alle Stufen nebeneinander auf Gras_5 |
| `01_Entwurf_RetroDiffusion.png` | Vorlage, 104 Farben, harte Transparenz |
| `02_Standard_Neutral5-braun.png` | Mit Neutral_1–6: Die mauve Flughaut springt zwischen Neutral_4 und dem bräunlichen Neutral_5 und wirkt fleckig-braun |
| `03_ohne-Neutral5_Flughaut-blau.png` | Ohne Neutral_5: Die hellen Stellen der Flughaut werden zu Wind_1, das ganze Tier wirkt blau |
| `04_ohne-Neutral5-Wind1.png` | Ohne Neutral_5 und Wind_1: Die Flughaut bleibt violettgrau. Verworfen, der Nutzer bevorzugt das Braun aus 02 |
| `05_Neutral5-braun_Risse-tuerkis_FINAL.png` | **Final:** Farben wie 02. Die Risse in Flügeln und Kamm sind türkis (#EBDF9E → Türkis_4, #C2B391 → Türkis_3), die Augen bleiben gelb (Bernstein_4) |

Türkis ist eigentlich für XP und Obelisken reserviert. Bei den dünnen Rissen hat der Nutzer es bewusst zugelassen.
Im Abgleich bleibt Türkis gesperrt und kommt nur über die feste Zuordnung (`-Map`) ins Bild.
