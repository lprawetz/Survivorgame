# Generierungsregeln für Gelände und Biome

Regeln, nach denen Welten pro Seed erzeugt werden. Vorbild ist die Natur: Wer die Regeln kennt, soll
das Gelände „lesen“ können (Wasser fließt bergab, oben wird es kahl, hinter dem Gebirge trocken).
Zufall entscheidet nur innerhalb dieser Regeln.

Status: **umgesetzt** (in der Gebirgsprobe `Scripts/World/Mountains/MountainProbe.cs`) · *geplant*

## Reihenfolge der Erzeugung

Jede Stufe darf nur auf die vorherigen reagieren:

**Höhe → Orte → Wasser → Wege → Klima → Bewuchs**

Wege kommen nach dem Wasser: Die Wegsuche weicht Seen aus und kreuzt Bäche nur, wo es sich lohnt. Am Ende muss jeder Ort
zu Fuß erreichbar und jeder Weg ablaufbar sein, sonst wird der Seed verworfen.

---

## 1. Berge und Fels

| Regel | Status |
|---|---|
| Berge steigen sanft an und sind größtenteils begehbar. Der Kamm hat Gipfel und Sättel. | **umgesetzt** |
| Schroffer Fels ist die Ausnahme: vereinzelte Felsstufen und wenige hohe Massive (zusammen rund 5 % der Fläche). | **umgesetzt** |
| **Legendäre Schmieden** liegen nur an hohen Felsmassiven, in einem nach Süden offenen Kessel. | **umgesetzt** (Hauptspiel: in neuen Welten, siehe [Gelaende.md](Gelaende.md)) |

## 2. Wege

| Regel | Status |
|---|---|
| Wege verbinden Dörfer. Sie meiden Steigung in Laufrichtung und legen an steilen Hängen Kehren an (höchstens etwa 0,42 steil). | **umgesetzt** |
| Über einen Berg führt der Weg durch einen Sattel im Kamm. | **umgesetzt** |
| Neue Wege nutzen vorhandene mit; so entstehen Kreuzungen. | **umgesetzt** |
| Besondere Orte (Schmiede, Bergsee, Arena) liegen an schmaleren Abzweigungen. | **umgesetzt** |
| Ein Weg kreuzt einen Bach als **Furt**; ein See liegt nie auf einem Weg. | **umgesetzt** |
| Über Flüsse führen Brücken oder Fähren. | *geplant* (Hauptwelt: Fährdörfer gibt es schon) |

## 3. Wasser folgt der Schwerkraft

| Regel | Status |
|---|---|
| Ein Bergsee liegt in flacher Lage am Berg, Nordseiten werden bevorzugt, weil sie schattig sind. | **umgesetzt** |
| Sein Bach folgt dem Gefälle ins Tiefland, fließt nie bergauf und wird unterwegs breiter. | **umgesetzt** |
| Bäche münden in einen Fluss, See oder ins Meer. | *geplant* (Probe: bis zum Rand der Welt) |
| Sumpf gibt es nur in flachen, tiefen und nassen Lagen (Mündungen, Seeufer, Senken), nie am Hang. | *geplant* |

## 4. Höhenstufen

Von unten nach oben, nie in anderer Reihenfolge:

| Höhe (Grundwert) | Zone | Boden | Bewuchs mit Kollision |
|---|---|---|---|
| bis Baumgrenze (270) | Wald | Wiese, Waldboden | unten Laub- und Nadelbäume, nach oben lichter; viel Unterholz, einzelne Steine |
| bis Baumgrenze + 130 | Sträucher | Gras, zunehmend lückig | Büsche, letzte kleine Bäume, Steine |
| darüber | karge Hochlage | Geröll, wenig Gras | Felsbrocken, einzelne große Blöcke |
| ab Schneegrenze (820) | Schnee | Schnee | nur auf Felsmassiven |

| Regel | Status |
|---|---|
| **Abseits der Wege** steht viel im Weg: Büsche, Steine und Bäume haben Kollision. Dickicht und Lichtungen wechseln sich ab. | **umgesetzt** |
| **Nordhänge** sind schattig: Baumgrenze bis zu 80 px tiefer, Schneegrenze bis zu 120 px. **Südhänge**: Baumgrenze bis zu 40 px höher. | **umgesetzt** |
| Die Hanglage wird großräumig gemessen (±48 px), dazu leichtes Rauschen, damit die Grenzen natürlich aussehen. | **umgesetzt** |
| Boden (Shader) und Bewuchs (C#) lesen dieselben Werte. | **umgesetzt** (Kanal A der Höhentextur) |
| Gletscher und Eisseen gibt es nur in den Hochlagen. | *geplant* |

---

## Geplante Regeln (Hauptwelt, `MapGenerator.cs`)

### 5. Feuchte und Regenschatten
- **Wind:** Pro Welt gibt es eine feste Windrichtung. Auf der Windseite eines Gebirges ist es feucht (Wald, Nasswiese), auf der Rückseite trocken (Halbwüste, Steppe, Wüste).
- **Wüste:** Sie liegt weit weg vom Wasser oder im Regenschatten, nie direkt am See. Ausnahme ist die Oase als bewusstes Sonderziel.
- **Ufer:** Je näher am Wasser, desto grüner, auch in trockenen Gegenden (Flussoase).

### 6. Übergänge zwischen Biomen
- **Nachbarschaft:** Zwei Biome dürfen nur angrenzen, wenn sie klimatisch nah beieinander liegen. Sonst muss das passende Übergangsbiom dazwischen (`SemiDesert`, `Highland`, `WetMeadow`, `ColdSteppe` …). Die Übergänge werden damit zur Pflicht.
- **Verbote:** Wüste direkt an Eis; Sumpf direkt an Wüste; Vulkan direkt an Sumpf ohne Ascheebene.
- **Breite:** In flachem Gelände sind Übergänge breit, am steilen Hang schmal.
- **Vulkan:** Asche liegt in Windrichtung (Ascheebene), Lavafelder liegen in Gefällerichtung (Vernarbte Hänge).

### 7. Formen im Gelände
- **Geröllhalde** am Fuß steiler Wände.
- **Schwemmkegel**, wo ein Tal oder Pass in die Ebene mündet: Kies, flache Bäche.

### 8. Orte
- **Dörfer:** Sie stehen auf flachem Boden, nahe am Wasser, aber nicht im Sumpf. Bevorzugt liegen sie an Kreuzungen, Furten oder Pass-Ausgängen.
- **Sonderorte** haben Lageregeln: Schmieden liegen an hohen Felsmassiven, Gräber am Wasser (schon so umgesetzt).

---

## Prüfen

```
Godot_console.exe --headless --path . Scenes/Probe/MountainProbe.tscn -- --check=100,200,300
```

Plant die Seeds ohne Bilder, läuft jeden Weg ab und meldet Länge, höchsten Punkt, Steigung und Reisezeit je Weg.
Einzelheiten: [Gebirge_Technik.md](Gebirge_Technik.md).
