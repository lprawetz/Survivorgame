# Generierungsregeln für Gelände und Biome

Regeln, nach denen Welten pro Seed erzeugt werden. Vorbild ist die Natur: Wer die Regeln kennt, soll
das Gelände „lesen“ können (Wasser fließt bergab, oben wird es kahl, hinter dem Gebirge trocken).
Zufall entscheidet nur innerhalb dieser Regeln.

Status: **umgesetzt** (in der Gebirgsprobe `Scripts/World/Mountains/MountainProbe.cs`) · *geplant*

## Reihenfolge der Erzeugung

Jede Stufe darf nur auf die vorherigen reagieren:

**Höhe → Wasser → Klima → Biom → Wege → Orte → Bewuchs**

So entsteht es auch in der Natur: Gebirge formen das Wasser, Wasser und Höhe das Klima, das Klima die
Pflanzen; Menschen bauen Wege und Dörfer dort, wo es sich anbietet.

**Ausnahme im Spiel:** Spielwichtige Wege (Pässe, Wege zu Zielen) werden *vor* dem Wasser festgelegt und
sind danach unantastbar. Die Natur weicht ihnen aus, nie umgekehrt. Am Ende muss jedes Ziel zu Fuß
erreichbar sein, sonst wird der Seed verworfen.

---

## 1. Wasser und Wege

| Regel | Status |
|---|---|
| Ein See liegt nie auf einem Weg. Abstand zum Wasser mindestens Wegbreite × 1,2 + 40 px Uferstreifen. | **umgesetzt** |
| Passt der See nicht: an andere Stellen im Bereich verschieben, dann kleiner versuchen (10 Größen × 16 Lagen). | **umgesetzt** |
| Passt gar nichts: aus dem Bergsee wird ein **Hochmoor** (Schilf, Büsche, vereinzelt Bäume). | **umgesetzt** |
| Ein Bach darf einen Weg kreuzen, dann wird dort eine **Furt** (der Weg bleibt begehbar). | **umgesetzt** |
| Wege kreuzen Flüsse und Seen sonst nur über Brücke oder Fähre. | *geplant* (Hauptwelt: Fährdörfer gibt es schon) |

## 2. Wasser folgt der Schwerkraft

| Regel | Status |
|---|---|
| Ein Bergsee liegt in einer Mulde direkt unter der höchsten Felswand seines Bereichs (Kar). Nordseiten werden bevorzugt, weil sie schattig sind. | **umgesetzt** |
| Der See ist entlang der Wand gestreckt. Zur Wand hin hat er nur einen schmalen Saum, zur offenen Seite ein breites, flaches Ufer. | **umgesetzt** |
| Ein See hat einen Abfluss, wenn ein tieferer Pass aus dem Bereich führt. Der Bach verlässt den See an der Uferstelle zum Ausgang, läuft neben dem Weg bergab und gräbt sich sein Bett. | **umgesetzt** |
| Wasser fließt nie bergauf: steigt der Pass wieder, endet der Bach. Führt kein tieferer Pass hinaus, bleibt es ein Karsee ohne Abfluss. | **umgesetzt** |
| Im Tiefland läuft der Bach noch ein Stück weiter und versickert dann. | **umgesetzt** (vorläufig, später: Mündung in Fluss oder See) |
| Flüsse entspringen im Gebirge, fließen ins Tiefland oder Meer und werden unterwegs breiter. | *geplant* |
| Sumpf gibt es nur in flachen, tiefen und nassen Lagen (Mündungen, Seeufer, Senken), nie am Hang. | *geplant* |

## 3. Höhenstufen

Von unten nach oben, nie in anderer Reihenfolge:

| Höhe (Grundwert) | Zone | Boden | Bewuchs |
|---|---|---|---|
| Talboden | Tiefland | Wiese | Laub- und Nadelwald |
| bis Baumgrenze (430) | Hochweide | Wiese (flach), Fels (steil) | Nadelbäume, Büsche |
| bis Baumgrenze + 150 | alpine Matten | lückiges Gras zwischen Fels | nur Büsche |
| darüber | Fels | Felsschichten, kalter Fels | nichts |
| ab Schneegrenze (820) | Schnee | Schnee auf flachen Stellen | nichts |

| Regel | Status |
|---|---|
| **Nordhänge** (Gelände fällt nach Norden ab) liegen im Schatten: Baumgrenze bis zu 140 px tiefer, Schneegrenze bis zu 210 px tiefer. | **umgesetzt** |
| **Südhänge** sind wärmer: Grenzen bis zu 60 px höher. | **umgesetzt** |
| Die Hanglage wird großräumig gemessen (±48 px), damit ganze Bergflanken einheitlich wirken. Dazu kommt ein leichtes Rauschen, damit die Grenzen nicht wie mit dem Lineal gezogen aussehen. | **umgesetzt** |
| Boden (Shader) und Bewuchs (C#) lesen dieselben Werte. Bäume stehen deshalb nie auf Fels über der Baumgrenze. | **umgesetzt** (Kanal A der Höhentextur) |
| Bäume nahe der Schneegrenze sind verschneit. | **umgesetzt** |
| Gletscher und Eisseen gibt es nur in den Hochlagen. | *geplant* |

---

## Geplante Regeln (Hauptwelt, `MapGenerator.cs`)

### 4. Feuchte und Regenschatten
- **Wind:** Pro Welt gibt es eine feste Windrichtung. Auf der Windseite eines Gebirges ist es feucht (Wald, Nasswiese), auf der Rückseite trocken (Halbwüste, Steppe, Wüste).
- **Wüste:** Sie liegt weit weg vom Wasser oder im Regenschatten, nie direkt am See. Ausnahme ist die Oase als bewusstes Sonderziel.
- **Ufer:** Je näher am Wasser, desto grüner, auch in trockenen Gegenden (Flussoase).

### 5. Übergänge zwischen Biomen
- **Nachbarschaft:** Zwei Biome dürfen nur angrenzen, wenn sie klimatisch nah beieinander liegen. Sonst muss das passende Übergangsbiom dazwischen (`SemiDesert`, `Highland`, `WetMeadow`, `ColdSteppe` …). Die Übergänge werden damit zur Pflicht.
- **Verbote:** Wüste direkt an Eis; Sumpf direkt an Wüste; Vulkan direkt an Sumpf ohne Ascheebene.
- **Breite:** In flachem Gelände sind Übergänge breit, am steilen Hang schmal.
- **Vulkan:** Asche liegt in Windrichtung (Ascheebene), Lavafelder liegen in Gefällerichtung (Vernarbte Hänge).

### 6. Formen im Gelände
- **Geröllhalde** am Fuß steiler Wände.
- **Schwemmkegel**, wo ein Tal oder Pass in die Ebene mündet: Kies, flache Bäche.
- **Pässe** führen über den tiefsten Punkt zwischen zwei Gipfeln (Sattel). In der Probe macht das der Wegrouter schon so ähnlich.

### 7. Wege und Orte
- **Wege:** Sie folgen den Höhenlinien und nehmen an steilen Stücken Serpentinen. Sie umgehen Wasser und Sumpf und kreuzen Flüsse an schmalen Stellen.
- **Dörfer:** Sie stehen auf flachem Boden, nahe am Wasser, aber nicht im Sumpf. Bevorzugt liegen sie an Kreuzungen, Furten oder Pass-Ausgängen.
- **Sonderorte** haben Lageregeln: Die Schmiede liegt an Fels oder Vulkan, Gräber liegen am Wasser (schon so umgesetzt).

---

## Prüfen

```
Godot_console.exe --headless --path . Scenes/Probe/MountainProbe.tscn -- --check=100,200,300
```

Erzeugt die Seeds ohne Bilder und meldet je Welt `Regel See/Weg: ok` (oder die Zahl der Wegpunkte am
Wasser), den kleinsten Abstand vom See zum Weg und die Zahl der Abflüsse. `--nostreams` schaltet die Bäche
zum Vergleich ab.
