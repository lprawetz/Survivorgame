# Gelände mit Dorfwegen: Technik, Entscheidungen, Stand

Übergabe-Dokument für die Geländemechanik. Die Regeln, *wo* was entsteht, stehen in
[Generierungsregeln.md](Generierungsregeln.md); offene Aufgaben in [TODO.md](TODO.md)
(Milestone „Welt im Stilprobe-Stil“).

**Zielbild:** Berge sind ansteigendes, größtenteils begehbares Gelände: unten Wald, dann Sträucher, oben karges
Geröll. Gebahnte Wege verbinden die Dörfer und folgen dem Gelände über Sättel und durch Wälder. Abseits stehen
Buschwerk und Geröll im Weg. Schroffe Felsmassive sind selten und besonderen Orten vorbehalten (Legendäre Schmiede).

**Stand:** Die Probe wurde am 31.12.2026 **gelöscht**; Szene, Code und Shader stehen zuletzt in Commit `f6ebfdb` (Tag `probe/gebirge-begehbar`; die frÃ¼here Massiv-Version: Tag `probe/gebirge-massiv`). Was sie an HÃ¶henwirkung besser konnte: [Gelaende.md](Gelaende.md#hÃ¶henwirkung-was-die-gelÃ¤ndeprobe-besser-konnte). Das Hauptspiel
hat ein eigenes, einfacheres Verfahren mit demselben Zielbild: [Gelaende.md](Gelaende.md). Dieses Dokument bleibt wegen der
Entscheidungen und ihrer Begründung.

## Dateien

| Datei | Inhalt |
|---|---|
| `Scenes/Probe/MountainProbe.tscn` | Probe-Szene (im Editor starten) |
| `Scripts/World/Mountains/MountainProbe.cs` | Ablauf, Bewegung, Kamera, Erreichbarkeit, Prüf- und Bildermodus |
| `Scripts/World/Mountains/MountainProbe.Terrain.cs` | Höhe, Orte, See und Bach, Wegsuche und Trassen, Höhenstufen |
| `Scripts/World/Mountains/MountainProbe.Growth.cs` | Bewuchs, Geröll, Häuser und ihre Kollision |
| `Shaders/MountainCommon.gdshaderinc` | Projektion, Raymarch, Sichtbereich (von beiden Shadern genutzt) |
| `Shaders/MountainTerrain.gdshader` | Boden: Licht, Schatten, Höhenstufen, Wasser, Schnitt im Sichtbereich |
| `Shaders/MountainSprite.gdshader` | Figuren und Objekte: Verdeckung durch Gelände, Silhouette der Figur |

## Aufbau

**Welt:** 6144 × 6144 px, etwa der Abstand zweier Dörfer im Hauptspiel (90 Kacheln). Höhenkarte mit 768 × 768 Zellen
(8 px je Zelle), als Textur `mt_height` an die Shader: R = Höhe (px), G = Weg, B = Wasser, A = Kälte.

**Ablauf von `Plan(seed)`:**

1. **Grundform** (`BaseHeight`): breiter Bergrücken quer durch die Welt, verbogener Umriss, Kammlinie mit Gipfeln und
   einem Hauptsattel, Hügel im Tiefland, vereinzelte Felsstufen.
2. **Orte** (`Place`): drei Dörfer im Tiefland (südlich, nördlich, am freien Ende des Rückens), Schmiede hoch oben,
   Bergsee, Arena. Gesucht wird jeweils der flachste passende Platz.
3. **Formen:** Felsmassiv um die Schmiede (`RaiseCrag`, nach Süden offen), dann Böden einebnen (`Level`, breit auslaufend).
4. **Wasser** (`AddLake`): See und Bach, der dem Gefälle bis an den Rand der Welt folgt.
5. **Wege** (`AddRoad`): Wegsuche (Dijkstra, 32-px-Raster, 16 Richtungen), glätten, Höhenprofil, Trasse ins Gelände legen.
   Der Weg von Dorf 1 nach 2 führt über einen Pass auf dem Kamm (`FindPass`). Schmiede, See und Arena bekommen einen
   schmaleren Pfad zum nächsten Weg.
6. **Bewuchs** (`PlanGrowth`): versetztes Raster (70 px), je Zelle höchstens ein Objekt nach Höhenstufe; Dickicht und
   Lichtungen wechseln sich ab.
7. **Prüfen:** Breitensuche mit der Begehbarkeit der Figur (`CheckReachable`), danach wird jeder Weg mit der echten
   Bewegung abgelaufen (`WalkRoad`). Schlägt etwas fehl, wird der nächste Seed genommen.

**Darstellung (Shader):**
- Schräg von oben, `s = p + h·(0, −lift)`, Raymarch über die Höhenkarte (72 Schritte + 6 Verfeinerungen).
- **Verdeckung:** Gelände verdeckt nur, was hinter ihm liegt, wenn es nach Norden steiler als 1,0 abfällt. Begehbar ist
  höchstens 0,9. Begehbare Hänge verdecken deshalb nie etwas, nur Felswände (und Bäume).
- Licht aus Westen, Schlagschatten, Wolkenschatten, Dunst. Farben nur aus der Palette, in Stufen.
- Objekte außerhalb des Bilds werden ausgeblendet und nicht aktualisiert.

**Sichtbereich um die Figur:** Ellipse mit Radius 150 px, höchstens 75 % durchsichtig. Durchsichtig wird nur, was die
Figur verdeckt. Hinter Fels erscheint ein waagerechter Schnitt auf Figurenhöhe.

**Kollision:**
- **Begehbar** (`Walkable`): Steigung am Fuß und ±8 px in 4 Richtungen ≤ 0,9, kein Wasser, kein Hindernis.
- **Hindernisse:** Kreise (`Block`), Suche über ein 64-px-Raster. Büsche und kleine Steine haben hier Kollision, im
  Hauptspiel nicht. Häuser sind Reihen von Kreisen.
- **Gleiten** (`Move`): an Wänden, Ufern und Hindernissen entlang statt hängenzubleiben.
- **Tempo** (`Pace`): auf dem Weg voll, abseits bremst die Steigung um bis zu 40 %.

## Entscheidungen (mit Begründung)

| Entscheidung | Warum |
|---|---|
| Ansteigendes, begehbares Gelände statt unbegehbarer Massive mit eingeschnittenen Pässen | Wunsch des Spielers: realitätsnäher, Wald → Sträucher → karger Fels. Ersetzt das frühere Zielbild. |
| Hänge auch abseits der Wege frei begehbar, aber mit viel Buschwerk und Geröll samt Kollision | Platz zum Ausweichen bleibt, Wege lohnen sich trotzdem |
| Schroffe Massive nur selten; Legendäre Schmieden liegen nur dort | Der Ort soll weithin als besonders auffallen |
| Felskessel der Schmiede nach Süden offen | Eine südliche Wand würde die Schmiede in dieser Ansicht verdecken |
| Bergweg mit festem Pass auf dem Kamm | Ohne ihn suchte sich der Weg tiefe Einschnitte oder lief außen um den Berg herum |
| Wege höchstens 0,42 steil angelegt | gut begehbar; notfalls schneidet der Weg ein |
| Wasser vor den Wegen | Die Wegsuche umgeht den See selbst; Bäche kreuzt sie als Furt |
| Draufsicht schräg von oben, **keine Iso-Perspektive**, `Persp = 0` (keine Parallaxe) | passt zu den Sprites; mit Parallaxe wirkte das Bild unruhig |
| **Absinken** hinter der Kamera verworfen (Taste T zum Vergleich) | die normale Ansicht war zielführender |
| Sichtbereich mit Schnitt auf Figurenhöhe; nur Verdecker werden durchsichtig | verzerrtes Gelände und ausgeblendete Objekte rundherum wirkten falsch |

## Testen

```
dotnet build
Godot_v4.8-stable_mono_win64_console.exe --headless --path . Scenes/Probe/MountainProbe.tscn -- --check=100,101,102
Godot_v4.8-stable_mono_win64_console.exe --path . Scenes/Probe/MountainProbe.tscn -- --shots=<Ordner> --seeds=4242,108
```

- **`--check=…`** (headless): plant jeden Seed einmal und meldet je Weg Länge, höchsten Punkt, steilste Stelle und
  Reisezeit, dazu Felsanteil, Hindernisse und das Tempo beim Geradeauslaufen abseits der Wege. Rund 4 s je Seed; viele
  Seeds auf mehrere Prozesse verteilen.
- **`--shots=<Ordner>`** (braucht ein Fenster): Übersicht, Stellen am Bergweg, abseits, Aussichtspunkte, alle Orte.
- **Im Spiel:** WASD laufen · R neue Welt · T Absinken · C Sichtbereich

**Messwerte** (Seeds 100–123 und 200–223): 46 von 48 passen im ersten Versuch, etwa 3–4 s je Welt. Wege höchstens 0,48 steil,
rund 5 % der Fläche sind Fels. Abseits kommt man geradeaus mit etwa 45 % des Wegtempos voran.

## Bekannte Schwächen / offen

- **Verworfene Seeds:** etwa 4 % (Pfad zur Schmiede oder Bergweg nicht gefunden, z. B. Seed 102, 200).
- **Kampf im Dickicht:** noch nicht mit Gegnern getestet; Dichte in `Growth` und `PlanGrowth` einstellbar.
- **Dichter Wald:** Kronen verdecken abseits viel, nur der Sichtbereich um die Figur hilft.
- **Furten** sind trockene Wegstücke im Bach, noch ohne Trittsteine oder Brücke.
- **Bäche** enden am Rand der Probewelt; später sollen sie in Fluss oder See münden.
- **Einbau ins Hauptspiel:** erledigt, mit eigenem Verfahren, siehe [Gelaende.md](Gelaende.md)
