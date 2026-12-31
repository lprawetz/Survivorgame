# Generierungsregeln für Gelände und Biome

Regeln, nach denen Welten pro Seed erzeugt werden. Vorbild ist die Natur: Wer die Regeln kennt, soll
das Gelände „lesen“ können (Wasser fließt bergab, oben wird es kahl, hinter dem Gebirge trocken).
Zufall entscheidet nur innerhalb dieser Regeln.

Status: **umgesetzt** (nur in der früheren Gebirgsprobe erprobt, sie ist seit dem 31.12.2026 gelöscht) · **Hauptspiel** (dort umgesetzt,
Technik in [Gelaende.md](Gelaende.md)) · **Neue Welten** (gilt für jede Welt,
die seit dem 31.12.2026 neu erzeugt wird, ältere behalten ihr Gelände; Übersicht als Karte: `Scenes/Probe/MapProbe.tscn`) · *geplant*

**Pflege:** Jeder neue Entschluss zu Gelände oder Biomen wird hier gleich mit eingetragen, auch wenn er erst geplant ist.

## Reihenfolge der Erzeugung

Jede Stufe darf nur auf die vorherigen reagieren:

**Höhe → Orte → Wasser → Wege → Klima → Bewuchs**

Wege kommen nach dem Wasser: Die Wegsuche weicht Seen aus und kreuzt Bäche nur, wo es sich lohnt. Am Ende muss jeder Ort
zu Fuß erreichbar und jeder Weg ablaufbar sein, sonst wird der Seed verworfen.

In **neuen Welten** (Wasser wird berechnet, siehe 3a; Biome folgen daraus, siehe 4a):

**Höhe → Niederschlag → Wasser → Biome → Orte → Wege mit Furten und Brücken → Bewuchs**

### Endlose Welt aus Flussgebieten

Entschluss vom 30.12.2026.

| Regel | Status |
|---|---|
| Die Welt ist **endlos** und besteht aus unregelmäßig geformten **Flussgebieten**, im Mittel etwa 1.000 Kacheln breit. | **Neue Welten** |
| Grenzen zwischen Flussgebieten sind **Wasserscheiden**: Bergkämme oder sanfte Schwellen. Kein Wasser überquert sie. | **Neue Welten** |
| Jedes Flussgebiet hat ein **eigenes Ziel fürs Wasser** (großer See oder Meer) und lässt sich allein aus dem Seed berechnen, egal in welcher Reihenfolge. | **Neue Welten** |
| Berechnet wird **im Hintergrund und mit Vorlauf**. Weit entfernte Gebiete werden gelöscht und bei der Rückkehr exakt gleich neu berechnet. | **Neue Welten** |
| Bestehende Welten behalten ihr Gelände, das neue gilt nur für neu erzeugte. | **Neue Welten** |

### Ruhe in der Landschaft

| Regel | Status |
|---|---|
| **Groß vor klein:** Wenige große Formen, mehrere Bildschirme breit, geben die Landschaft vor. Kleine verändern sie nur leicht. | **Neue Welten** |
| **Unten ruhig, oben rau:** Je höher das Gelände, desto stärker das Auf und Ab. | **Neue Welten** |
| **Viel Tiefland, wenig Gipfel.** | **Neue Welten** |
| **Klima ändert sich langsam:** Feuchtigkeit und Temperatur wechseln nur über weite Strecken. | **Neue Welten** |
| **Eine Senke, ein Charakter:** Jede Senke wird als Ganzes See, Sumpf oder üppiger Bewuchs. | **Neue Welten** |
| **Keine Schnipsel:** Zu kleine Biomflecken gehen im Nachbarn auf. | **Neue Welten** |

---

## 1. Berge und Fels

| Regel | Status |
|---|---|
| Berge steigen sanft an und sind größtenteils begehbar. Der Kamm hat Gipfel und Sättel. | **umgesetzt** |
| Schroffer Fels ist die Ausnahme: vereinzelte Felsstufen und wenige hohe Massive (zusammen rund 5 % der Fläche). | **umgesetzt** |
| **Legendäre Schmieden** liegen nur an hohen Felsmassiven, in einem nach Süden offenen Kessel. | **umgesetzt** (Hauptspiel: in neuen Welten, siehe [Gelaende.md](Gelaende.md)) |

### Große Gebirgszüge

Entschluss vom 30.12.2026.

| Regel | Status |
|---|---|
| In großen Abständen gibt es **große Gebirgszüge** mit **Hochebenen** auf etwa 400 Höhe und Gipfeln bis etwa 900. Nie direkt am Start. | **Neue Welten** |
| Dazwischen liegen nur kleinere, niedrigere Gebirge ohne Eis und Vulkane. | **Neue Welten** |
| **Eis- und Vulkangebiete gibt es nur in großen Gebirgszügen**, und nur weiter draußen in der Welt. | **Neue Welten** |
| Jeder Gebirgszug ist als Ganzes entweder vereist oder vulkanisch, nie beides. Der Rest ist normales Gebirge mit Hochweiden. | **Neue Welten** |
| Kaltes Tiefland ist Kältesteppe, nicht Eiswüste. | **Neue Welten** |
| **Legendäre Schmieden** entstehen in neuen Welten nur in großen Gebirgszügen, oberhalb der Hochebenen (ab Höhe 480) und abseits von Wasser und Lava. | **Neue Welten** |

### Lava

| Regel | Status |
|---|---|
| Lava läuft aus den Gipfeln der Vulkane **auf denselben Wegen bergab wie Wasser**, je Gipfel mehrere Ströme. | **Neue Welten** |
| Sie **kühlt unterwegs ab**: erst glühend, dann erstarrt. Danach endet der Strom, er kommt also nur eine begrenzte Strecke weit. Im Flachen kühlt sie schneller ab als am Steilhang. | **Neue Welten** |
| Am Wasser erstarrt sie sofort. In einer Mulde bleibt ein kleiner Lavasee. | **Neue Welten** |
| Der Boden daneben ist verbrannt (Vernarbte Hänge). | **Neue Welten** |
| **Glühende Lava ist nicht passierbar**, erstarrte ist normal begehbar. | **Neue Welten** |
| **Nur echte Lava glüht:** Risse im Vulkanboden sind dunkel, damit man sie nicht mit Lava verwechselt. | **Neue Welten** |
| Auch abseits der Wege führen an manchen Stellen Trittsteine oder Steinbrücken über den Strom. Kein Stück Land ist ringsum von Lava eingeschlossen. | **Neue Welten** |
| Weg trifft großen Lavastrom: **behelfsmäßige Steinbrücke**, sichtbar einfacher als die ausgebauten Brücken über Flüsse. Nahe am Krater sind die Ströme breit, weiter unten schmal. | **Neue Welten** |
| Weg trifft kleinen Lavalauf: **Trittsteine**. Wie eine Furt, aber die Charaktere springen sichtbar von Fels zu Fels und treten nie in die Lava. | **Neue Welten** |

### Hügel und Dünen

| Regel | Status |
|---|---|
| **Wiese und Wald** haben sanfte, breite Hügel (bis etwa 75 hoch). | **Hauptspiel** |
| Die **Wüste** hat Dünen (bis etwa 55 hoch): flache Seite nach Westen, steilere nach Osten. | **Hauptspiel** |
| Hügel und Dünen sind überall begehbar und bilden nie Wände. Man erkennt sie nur an Licht und Schatten. | **Hauptspiel** |
| **Flach bleiben** Sümpfe, Ufer, Dörfer und andere feste Orte. Zum Rand hin laufen die Hügel aus. | **Hauptspiel** |
| Am Fuß der Berge gehen Hügel in den Berghang über, sie liegen nie obendrauf. | **Hauptspiel** |
| Neue Geländeformen verschieben in bestehenden Welten keine Wege und Orte. | **Hauptspiel** |

### Lesbarkeit und Tiefe

| Regel | Status |
|---|---|
| **Was sperrt, sieht auch so aus:** dunkle Felswand mit Schichten, dunkle Linie und Schatten am Fuß, möglichst mit hellem Grat. Das gilt für alle Himmelsrichtungen. | **Hauptspiel** |
| Was nicht sperrt (z. B. Risse im Boden), darf nicht wie eine Kante aussehen. | **Hauptspiel** |
| Das Licht kommt immer von links oben. Felsen werfen lange Schatten, Mulden sind dunkler. | **Hauptspiel** |
| Die Kamera zoomt ab Höhe 150 sanft heraus, ab 420 auf 75 %. | **Hauptspiel** |
| **Nebel** gibt es nur hoch oben: ab Höhe 250, voll ab 400. Kleine Erhebungen lösen nie Nebel aus. | **Hauptspiel** |
| In neuen Welten sind die Höhenunterschiede größer: Dort liegt Schnee im Gebirge erst ab 680, und im Nebel verschwindet erst, was etwa 120 bis 370 tiefer liegt. | **Neue Welten** |
| Im Nebel liegt nur, was deutlich tiefer ist als die Gruppe. Gegner, Geschosse und Beute bleiben immer klar. | **Hauptspiel** |

## 2. Wege

| Regel | Status |
|---|---|
| Wege verbinden Dörfer. Sie meiden Steigung in Laufrichtung und legen an steilen Hängen Kehren an (höchstens etwa 0,42 steil). | **umgesetzt** |
| Über einen Berg führt der Weg durch einen Sattel im Kamm. | **umgesetzt** |
| Neue Wege nutzen vorhandene mit; so entstehen Kreuzungen. | **umgesetzt** |
| Besondere Orte (Schmiede, Bergsee, Arena) liegen an schmaleren Abzweigungen. | **umgesetzt** |
| Ein Weg kreuzt einen Bach als **Furt**; ein See liegt nie auf einem Weg. | **umgesetzt** |
| Über Flüsse führen gemauerte Brücken, zu Grabinseln Fähren. Wege in der Nähe teilen sich eine Brücke. | **Neue Welten** (Fähren auch in älteren) |
| Im Gebirge winden sich Wege zwischen den Felskuppen hindurch, statt sie zu durchschneiden. | **Neue Welten** |

## 3. Wasser folgt der Schwerkraft

| Regel | Status |
|---|---|
| Ein Bergsee liegt in flacher Lage am Berg, Nordseiten werden bevorzugt, weil sie schattig sind. | **umgesetzt** |
| Sein Bach folgt dem Gefälle ins Tiefland, fließt nie bergauf und wird unterwegs breiter. | **umgesetzt** |
| Bäche münden in einen Fluss, See oder ins Meer. | *geplant* (Probe: bis zum Rand der Welt) |
| Sumpf gibt es nur in flachen, tiefen und nassen Lagen (Mündungen, Seeufer, Senken), nie am Hang. | *geplant* |

### 3a. Wasserfluss wird berechnet

Entschluss vom 30.12.2026: Niederschlag fällt auf das Gelände und läuft rechnerisch bergab. Daraus ergeben sich alle Gewässer.

| Regel | Status |
|---|---|
| Je Gegend gibt es einen festen **Niederschlag**. Er richtet sich nach dem Klima, nicht nach dem fertigen Biom, weil das Biom selbst vom Wasser abhängt. | **Neue Welten** |
| Für jedes Gewässer steht fest, **wohin es fließt**. | **Neue Welten** |
| Die **Wassermenge** entscheidet: wenig = Sumpf oder üppiger Bewuchs, mehr = Wasserlauf, mehrere Wasserläufe zusammen = Fluss. | **Neue Welten** |
| Ein See steht nie höher als das Gelände, aus dem sein Wasser kommt. Tiefe Bergsenken laufen nicht bis zum Rand voll, dort liegt ein kleiner See im Talgrund. | **Neue Welten** |
| Wasser gräbt Täler. Ein Lauf steigt flussabwärts nie an. | **Neue Welten** |
| In der **Wüste** fällt fast kein Niederschlag. Dort entspringen keine Flüsse, sie fließen nur aus feuchteren Gegenden hindurch. An ihren Ufern liegt ein schmaler **Grünstreifen**, der über Halbwüste nach und nach in Wüste übergeht. | **Neue Welten** |
| **Oasen** können in tiefen Wüstensenken entstehen: ein kleiner Teich mit Grün darum. Sie sind selten und kein Muss. | **Neue Welten** |
| **Über der Bewuchsgrenze** (250) gibt es nur Wasserläufe, keinen Sumpf und keinen üppigen Bewuchs. | **Neue Welten** |
| **Wasserläufe** sind seicht und überall begehbar, **Flüsse** sperren. | **Neue Welten** |
| Man **sieht**, was begehbar ist: Wasserläufe sind schmal (etwa eine halbe Kachel, an der Quelle spitz, vor der Mündung breiter). Seichte Stellen in Flüssen haben Kiesbänke und Steine. | **Neue Welten** |
| Flüsse haben in Abständen (im Mittel alle 30 bis 60 Kacheln) **seichte Stellen**, an denen man hinüberkommt. Kein Stück Land ist ringsum von Flüssen eingeschlossen. | **Neue Welten** |
| Wo ein Wasserlauf über eine Felskante fällt, ist er ein kleiner Wasserfall. | **Neue Welten** |
| Weg trifft Wasserlauf: **Furt**. Der Weg läuft sichtbar durch, ist im Wasser aber dunkel, grau und voller Steine. Weg trifft Fluss: **Brücke**, nur im Ausnahmefall eine seichte Stelle. | **Neue Welten** |

## 4. Höhenstufen

Von unten nach oben, nie in anderer Reihenfolge. Die Werte der Tabelle gelten für die Probe; im Hauptspiel sind die Berge
niedriger: Wald bis 150, Sträucher bis 250, darüber Geröll und Fels, Schnee ab etwa 455.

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

### 4a. Biome folgen der Höhe

Entschluss vom 30.12.2026, ersetzt die feste Zuordnung „Biom bestimmt Höhe“. Die Welt entsteht zuerst als durchgehendes
Höhenbild, danach bekommt jede Stelle das Biom, das zu Höhe, Lage und Nachbarn passt.

| Regel | Status |
|---|---|
| Höhen gelten wie **über Normalnull**: 0 ist der Meeresspiegel. | **Neue Welten** |
| Gelände hat keine feste Höhe, sondern verläuft in einem **Höhenbereich**: Ufer und Sumpf 0–20, Wüste 0–120, Wiese und Wald 0–150, Gebirge 150–800, einzelne Gipfel bis etwa 900. | **Neue Welten** |
| **Ufer und Küstensumpf** liegen knapp über 0 und sind fast eben. Eine Erhebung im Sumpf wird zu Wiese. | **Neue Welten** |
| In **Senken** sammelt sich Wasser. Dort entsteht Sumpf oder üppiger Bewuchs (Wald, Wiese mit vielen Sträuchern). | **Neue Welten** |

---

## Geplante Regeln (Hauptwelt, `MapGenerator.cs`)

### 5. Feuchte und Regenschatten
- **Wind:** Pro Welt gibt es eine feste Windrichtung. Auf der Windseite eines Gebirges ist es feucht (Wald, Nasswiese), auf der Rückseite trocken (Halbwüste, Steppe, Wüste).
- **Wüste:** Sie liegt weit weg vom Wasser oder im Regenschatten, nie direkt am See. Ausnahme ist die Oase als bewusstes Sonderziel.
- **Ufer:** Je näher am Wasser, desto grüner, auch in trockenen Gegenden (Flussoase).

### 6. Übergänge zwischen Biomen
- **Nachbarschaft:** Zwei Biome dürfen nur angrenzen, wenn sie klimatisch nah beieinander liegen. Sonst muss das passende Übergangsbiom dazwischen (`SemiDesert`, `Highland`, `WetMeadow`, `ColdSteppe` …). Die Übergänge werden damit zur Pflicht.
- **Verbote:** Wüste direkt an Eis; Sumpf direkt an Wüste; Vulkan direkt an Sumpf ohne Ascheebene.
- **Inseln** richten sich nach ihrer Umgebung: Im Eisgebiet und direkt daneben gibt es keine grünen Inseln mit Palmen, auch nicht in gefrorenem Wasser (**Neue Welten**; dort sind natürliche Inseln überhaupt selten).
- **Breite:** In flachem Gelände sind Übergänge breit, am steilen Hang schmal.
- **Vulkan:** Asche liegt in Windrichtung (Ascheebene), Lavafelder liegen in Gefällerichtung (Vernarbte Hänge).

### 7. Formen im Gelände
- **Geröllhalde** am Fuß steiler Wände.
- **Schwemmkegel**, wo ein Tal oder Pass in die Ebene mündet: Kies, flache Bäche.

### 8. Orte
- **Dörfer:** Zwischen zwei Dörfern liegen mindestens **80 Kacheln** (von Dorfmitte zu Dorfmitte), auch bei Fährdörfern (Entschluss vom 30.12.2026, **Neue Welten**). Sie stehen auf flachem Boden, gern am Seeufer, aber nicht im Sumpf (**Neue Welten**). Bevorzugt liegen sie an Kreuzungen, Furten oder Pass-Ausgängen.
- **Sonderorte** haben Lageregeln: Schmieden liegen an hohen Felsmassiven (in neuen Welten nur in großen Gebirgszügen), Gräber auf Inseln in großen Gewässern. In neuen Welten liegt die Grabinsel vor dem Steg eines gewöhnlichen Seedorfs, das dadurch zum Fährdorf wird (**Neue Welten**).
- **Horte** der Legendären Gegner liegen im Biom ihres Gegners. Die **Gezeitenmutter** haust an den Ufern von Seen und Meer, nicht an Flüssen und nicht am Eis (Entschluss vom 31.12.2026, **Neue Welten**). Kein Hort liegt näher als 500 px an einem Dorf oder auf einem abgeschnittenen Flecken Land unter 3000 Kacheln (**Neue Welten**).

---

## Prüfen

```
Godot_console.exe --headless --path . Scenes/Probe/MapProbe.tscn -- --check=7,21,99
Godot_console.exe --headless --path . Scenes/Probe/MapProbe.tscn -- --maps=Ordner --seeds=7,21
```

Prüft die neue Weltgenerierung (gleiches Ergebnis bei Neuberechnung, Wasser nie bergauf, jeder Lauf erreicht das Meer, saubere
Gebietsgrenzen, verbotene Nachbarn, kein eingeschlossenes Land) und misst Rechenzeit und Speicher. Der zweite Befehl speichert Karten als Bilder.
