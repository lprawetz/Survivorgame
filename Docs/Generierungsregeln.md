# Generierungsregeln für Gelände und Biome

Regeln, nach denen Welten pro Seed erzeugt werden. Vorbild ist die Natur: Wer die Regeln kennt, soll
das Gelände „lesen“ können (Wasser fließt bergab, oben wird es kahl, hinter dem Gebirge trocken).
Zufall entscheidet nur innerhalb dieser Regeln.

Status: **Hauptspiel** (im Spiel umgesetzt,
Technik in [Gelaende.md](Gelaende.md)) · **Neue Welten** (gilt für jede Welt,
die seit dem 31.12.2026 neu erzeugt wird; Übersicht als Karte: `Scenes/Probe/MapProbe.tscn`) ·
**Generation 5** (gilt nur für Welten ab Generation 5, seit 02.01.2027 mit Schrägansicht; Zielbild in
[Gelaende_Zielbild.md](Gelaende_Zielbild.md)) · *geplant* (mit „war in der Probe“: nur in der gelöschten Geländeprobe
erprobt, im Spiel noch nicht)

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
| Berge steigen sanft an und sind größtenteils begehbar. Der Kamm hat Gipfel und Sättel. | **Hauptspiel** |
| **Legendäre Schmieden** liegen nur an hohen Felsmassiven, in einem nach Süden offenen Kessel. | **Hauptspiel** |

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

### Grate, Gipfel und Sättel

Entschluss vom 01.01.2027. Große flache Gebiete darf es im Tief- und im Hochland geben, aber im Gebirge soll man Auf- und
Abstieg deutlich spüren.

| Regel | Status |
|---|---|
| Im Gebirge liegt **alle 10 bis 14 Zellen (rund 3.000 px) ein Kamm**: oben scharf, zum Tal hin flacher auslaufend. So ist fast immer ein Hang oder Kamm im Bild. | **Generation 5** |
| **Entlang des Kamms wechseln Gipfel und Sättel.** Ein Sattel ist etwa ein Drittel so hoch wie die Gipfel daneben. | **Generation 5** |
| Die Kämme eines Massivs **streichen ungefähr in dieselbe Richtung**, dazwischen liegen Längstäler. Von den Kämmen laufen kürzere Rippen herab. | **Generation 5** |
| Die Kämme entstehen **vor dem Wasserlauf**: Bäche sammeln sich in den neuen Tälern, nie auf einem Grat. | **Generation 5** |
| **Wege gehen über Sättel**: In der Wegsuche kostet jeder Höhenmeter hinauf und hinab (`RoadMap.Climb`). Darum nimmt ein Weg über einen Kamm den niedrigsten Übergang: einen Sattel oder das Ende eines Kamms. Das Zufallsrauschen der Wegkosten ist im Gebirge schwächer, damit die Form des Geländes entscheidet. | **Generation 5** |
| **Bergdörfer liegen im Tal**: Fällt ein Dorfplatz ins Gebirge, steigt er dem Gefälle nach bis zum Bach ab und rückt daneben (640 bis 1020 px quer zum Tal, der Bach läuft am Dorf vorbei). Solche Plätze werden bevorzugt, damit Wege zwischen Bergdörfern über die Kämme führen (`VillageManager.ValleySpots`). | **Generation 5** |
| Hochebenen großer Gebirgszüge und das Vorland bleiben weitgehend ohne diese Kämme. | **Generation 5** |

Umsetzung: `BasinWorld.Crests`. Der Mittelwert der Höhe bleibt etwa gleich, Täler werden tiefer und Kämme höher.

### Massive, Pässe und Flachlandhügel

Entschluss vom 02.01.2027 (Zielbild). Leitsatz: keine Miniaturen. Jede Steigung überragt die Figur deutlich, Berge überragen
sie um ein Vielfaches.

| Regel | Status |
|---|---|
| Berge bestehen aus **begehbaren Hängen** (Wald → Sträucher → Geröll) und **unbegehbaren Massiven**. | **Generation 5** |
| **Fast jedes Gebirge hat ein Massiv** (rund 95 %). Sein Kern liegt nicht immer in der Mitte: Er kann auch eine Felswand am Rand sein, hinter der die andere Seite begehbar ansteigt, oder mehrere Gipfel mit begehbarem Gelände dazwischen. | **Generation 5** |
| Massive ragen **250 bis 1.200** über das Gelände darunter, mit steiler Wand am Rand und spitzen Graten innen. Sperrend ist ein Massiv, wo es mehr als 150 aufragt. | **Generation 5** |
| **Pässe entstehen aus dem Gelände**, als Sattel oder Tal zwischen zwei Massiven. Nichts wird in den Fels gefräst. Manche Pässe nutzt ein Weg, andere muss man selbst finden. | **Generation 5** |
| **Flachlandhügel** sind größer (150 bis 300) als früher, aber seltener. Dazwischen liegt wirklich flaches Land. Ein Teil davon sind **Tafelberge** mit schroffem, unpassierbarem Felsabbruch. | **Generation 5** |
| Begehbarkeit richtet sich nach der **Steigung am Boden**. Was zu steil ist, ist Felswand und sperrt. | **Generation 5** |
| **Bergauf** geht es abseits der Wege bis zu 20 % langsamer, bergab und auf Wegen nicht. | **Generation 5** |

Umsetzung: `BasinWorld.CoreShape`, `HillShape`, `TerrainMap.ComputeProjected`.

### Tunnel und versteckte Täler

| Regel | Status |
|---|---|
| **Jedes ringsum eingeschlossene Tal bekommt einen Tunnel** nach draußen: den kürzesten geraden Gang durch den Fels. | **Generation 5** |
| Ein Tunnel ist kein Szenenwechsel: eine Öffnung in der Felswand, darin ein dunkler Gang mit Fackellicht im durchsichtigen Kreis. Für Gegner ist er ein Korridor. | **Generation 5** |
| Ein Dorf in einem solchen Tal ist **versteckt** und nur durch den Tunnel erreichbar. Darauf weisen subtile Hinweise hin (Fackelschein, Rauch, Trampelpfad). | **Generation 5** (Hinweise *geplant*) |
| Höhlen mit Innenleben (Kammern, Gegner, Schätze) | *geplant* (TODO) |

Umsetzung: `TunnelMap`.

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

### Flaches Land

In Generation 5 gibt es die früheren kleinen Hügel (bis 75) und Dünen (bis 55) nicht mehr. An ihre Stelle treten die seltenen
großen Flachlandhügel (siehe oben).

| Regel | Status |
|---|---|
| **Flach bleiben** Sümpfe, Ufer, Dörfer und andere feste Orte. Zum Rand hin laufen Hügel und Massive aus. | **Hauptspiel** |
| Am Fuß der Berge gehen Hügel in den Berghang über, sie liegen nie obendrauf. | **Hauptspiel** |

### Lesbarkeit und Tiefe

| Regel | Status |
|---|---|
| **Was sperrt, sieht auch so aus:** dunkle Felswand mit Schichten, dunkle Linie und Schatten am Fuß, möglichst mit hellem Grat. Das gilt für alle Himmelsrichtungen. | **Hauptspiel** |
| Was nicht sperrt (z. B. Risse im Boden), darf nicht wie eine Kante aussehen. | **Hauptspiel** |
| Das Licht kommt immer von links oben. Felsen werfen lange Schatten, Mulden sind dunkler. | **Hauptspiel** |
| Schnee liegt im Gebirge ab 680. Im Talnebel verschwindet, was etwa 120 bis 370 tiefer liegt als der tiefste Spieler. | **Neue Welten** |
| Im Nebel liegt nur, was deutlich tiefer ist als die Gruppe. Gegner, Geschosse und Beute bleiben immer klar. | **Hauptspiel** |
| **Schrägansicht:** Ein Punkt der Höhe h erscheint h px weiter oben. Figuren und Objekte stehen gezeichnet auf dem Boden, die Spiellogik bleibt flach. Keine echte Perspektive. | **Generation 5** |
| **Gelände verdeckt**, was dahinter liegt. Verdeckte Gegner, Geschosse und Beute zeigen sich als Silhouette. Um jeden Spieler wird durchsichtig, was ihn verdeckt, mit Schnitt auf Figurenhöhe. | **Generation 5** |
| **Fels** wie in der Probe: an Wänden Felsbänder alle 46 Höhe, oben kühles Grau, Schnee auf Gipfeln. | **Generation 5** |
| **Kein Zoom nach Höhe** (im Koop unfair). An **Aussichtspunkten** (Pässe, Kuppen, mit Steinmann markiert) zoomt die Kamera langsam heraus, aber nur, wenn alle Spieler dort stehen. | **Generation 5** |
| **Dunst** nach Entfernung gibt es immer. **Talnebel** gibt es nur unterhalb des tiefsten Spielers: Solange einer unten ist, bleibt das Tal klar. | **Generation 5** |
| **Fliegende Gegner** halten eine Flughöhe über dem Gelände, werfen einen Schatten und werden nie verdeckt. | **Generation 5** |
| Bäume sind etwa 25 % größer (Maßstab Figur 1 : Baum 4 : Hügel 2–3 : Massiv bis 12–13). | **Generation 5** |

## 2. Wege

| Regel | Status |
|---|---|
| Wege verbinden Dörfer. Sie meiden Steigung in Laufrichtung und legen an steilen Hängen Kehren an (höchstens etwa 0,42 steil). | *geplant* (war in der Probe) |
| Über einen Berg führt der Weg durch einen Sattel im Kamm. | **Hauptspiel** |
| Neue Wege nutzen vorhandene mit; so entstehen Kreuzungen. | *geplant* (war in der Probe) |
| Besondere Orte (Schmiede, Bergsee, Arena) liegen an schmaleren Abzweigungen. | *geplant* (war in der Probe) |
| Ein Weg kreuzt einen Bach als **Furt**; ein See liegt nie auf einem Weg. | **Hauptspiel** |
| Über Flüsse führen gemauerte Brücken, zu Grabinseln Fähren. Wege in der Nähe teilen sich eine Brücke. | **Neue Welten** |
| Im Gebirge winden sich Wege zwischen den Felskuppen hindurch, statt sie zu durchschneiden. | **Neue Welten** |

## 3. Wasser folgt der Schwerkraft

| Regel | Status |
|---|---|
| Ein Bergsee liegt in flacher Lage am Berg, Nordseiten werden bevorzugt, weil sie schattig sind. | *geplant* (war in der Probe) |
| Sein Bach folgt dem Gefälle ins Tiefland, fließt nie bergauf und wird unterwegs breiter. | *geplant* (war in der Probe) |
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
| Wo ein Wasserlauf über eine Felskante fällt, ist er ein kleiner Wasserfall. Ab Generation 5 gilt das an jeder Stufe im Wasser, die zur Kamera hin abfällt. | **Neue Welten** |
| Weg trifft Wasserlauf: **Furt**. Der Weg läuft sichtbar durch, ist im Wasser aber dunkel, grau und voller Steine. Weg trifft Fluss: **Brücke**, nur im Ausnahmefall eine seichte Stelle. | **Neue Welten** |

## 4. Höhenstufen

Von unten nach oben, nie in anderer Reihenfolge. Werte im Spiel (Grundwert, `TreeLine`/`ShrubLine` in C# und im Shader):

| Höhe | Zone | Boden | Bewuchs mit Kollision |
|---|---|---|---|
| bis 150 | Bergwald | Wiese, Waldboden | Laub- und Nadelbäume, nach oben lichter; Unterholz, einzelne Steine |
| bis 250 | Sträucher | Gras, zunehmend lückig | Büsche, letzte kleine Bäume, Steine |
| darüber | karge Hochlage | Geröll, wenig Gras, oben kühles Grau | Felsbrocken, einzelne große Blöcke |
| ab 680 | Schnee | Schnee | – |

| Regel | Status |
|---|---|
| **Abseits der Wege** steht viel im Weg: Büsche, Steine und Bäume haben Kollision. Dickicht und Lichtungen wechseln sich ab. | **Hauptspiel** |
| **Nordhänge** sind schattig: Baumgrenze bis zu 80 px tiefer, Schneegrenze bis zu 120 px. **Südhänge**: Baumgrenze bis zu 40 px höher. | *geplant* (war in der Probe) |
| Die Hanglage wird großräumig gemessen (±48 px), dazu leichtes Rauschen, damit die Grenzen natürlich aussehen. | *geplant* (war in der Probe) |
| Boden (Shader) und Bewuchs (C#) lesen dieselben Werte. | **Hauptspiel** |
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
- **Dorfform aus dem Gelände** (Entschluss vom 02.01.2027, **Generation 5**):
  - Bergdorf im Tal oder am Nord-Süd-Hang → **Straßendorf**. Sonst **Rund-** oder **Haufendorf**.
  - Eingeebnet wird nur im Kleinen: eine **Terrasse** je Haus und für den Dorfplatz. Der Rest folgt dem Gelände.
  - *Geplant:* Umriss als Baumaske (flach genug, kein Wasser, kein Fels), **Hangdorf** mit Häuserreihen entlang der
    Höhenlinien, Mauer und Ruhezone entlang des Umrisses.
- **Verdeckte Orte** sind erlaubt, auch direkt nördlich hoher Kämme (**Generation 5**). *Geplant:* Betritt ein Spieler den
  Ort, wird das verdeckende Gelände über der ganzen Fläche durchsichtig. Bis dahin übernimmt das der Kreis um jeden Spieler.
- **Horte** der Legendären Gegner liegen im Biom ihres Gegners. Die **Gezeitenmutter** haust an den Ufern von Seen und Meer, nicht an Flüssen und nicht am Eis (Entschluss vom 31.12.2026, **Neue Welten**). Kein Hort liegt näher als 500 px an einem Dorf oder auf einem abgeschnittenen Flecken Land unter 3000 Kacheln (**Neue Welten**).

### 9. Gegner im Gelände (Generation 5)

| Regel | Status |
|---|---|
| Gegner entstehen nur auf Boden, der vom Spieler aus erreichbar ist, und außerhalb des Bildes. Nie im Massiv und nie auf unerreichbarem Fels. Ihr Weg zum Spieler ist höchstens etwa 2.000 px lang. | **Generation 5** |
| Wer abgeschnitten ist (der Weg ist länger als 2.800 px, etwa weil der Spieler über einen Pass entkommen ist) oder festsitzt, wird außerhalb des Bildes ersetzt. | **Generation 5** |
| **Wegfindung in zwei Stufen** für alle Gegner: Ein grobes Feld für das Gelände (Massive, Felswände, Wasser) übernimmt, wo das feine Feld (Häuser, Bäume, Felsen) nicht weiterweiß. Bosse nutzen beide, nur nicht beim Sturmangriff. Flieger nutzen keines. | **Generation 5** |
| Felswände halten Geschosse auf. | **Generation 5** |

---

## Prüfen

```
Godot_console.exe --headless --path . Scenes/Probe/MapProbe.tscn -- --check=7,21,99
Godot_console.exe --headless --path . Scenes/Probe/MapProbe.tscn -- --maps=Ordner --seeds=7,21
```

Prüft die neue Weltgenerierung (gleiches Ergebnis bei Neuberechnung, Wasser nie bergauf, jeder Lauf erreicht das Meer, saubere
Gebietsgrenzen, verbotene Nachbarn, kein eingeschlossenes Land) und misst Rechenzeit und Speicher. Der zweite Befehl speichert Karten als Bilder.
