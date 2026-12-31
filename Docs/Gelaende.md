# Gelände im Hauptspiel: Berge, Dichte, Wege

Seit Dezember 2026 fest in der Spielwelt. Entstanden aus einer inzwischen gelöschten
Geländeprobe ([Gebirge_Technik.md](Gebirge_Technik.md)); allgemeine Lageregeln stehen in [Generierungsregeln.md](Generierungsregeln.md).

## Was entsteht

- **Berge** steigen vom Rand her an: Bergwald (bis Höhe 150) → Sträucher (bis 250) → Geröll und Fels, ab etwa 455 Schnee.
  Im Inneren wechseln Gipfel und Täler. Felskuppen mit Wänden stehen dazwischen; ihr Rand ist abschnittsweise Hang, so
  kommt man auf die meisten hinauf.
- **Hügel und Dünen:** Wiese und Wald haben sanfte Kuppen (bis etwa 75), die Wüste Dünen (bis etwa 55). Sie sind überall
  begehbar und nur an Licht und Schatten zu erkennen. Ufer, Sümpfe, Dörfer und andere Orte bleiben flach.
- **Begehbar** (Fläche, auf der eine Figur mit Radius 14 stehen kann): Gebirge und Wald rund 70 %, Wiese rund 90 %.
  Büsche haben Kollision, Schilf nicht.
- **Wiese, Hochweide, Nasswiese:** überwiegend Büsche in lockeren Gruppen, sehr wenige Bäume, hin und wieder ein Fels.
- **Wald:** Bäume, Büsche, einzelne Felsen und kleine Lichtungen (gut drei Viertel der Zellen zu 1050 px haben eine).
- **Wege** verbinden benachbarte Dörfer von Tor zu Tor, meiden Wasser und steile Hänge und bleiben auf voller Breite frei.
  Ist kein trockener Weg möglich, gibt es keinen.
- **Legendäre Schmieden** liegen ab Generation 3 in einem nach Süden offenen Felskessel hoch im Gebirge.
  Ältere Welten behalten ihre Schmieden am Fuß der Berge, damit entdeckte Orte stimmen. Dorthin führt absichtlich kein Weg.

## Neue Weltgenerierung (Generation 4)

Seit dem 31.12.2026 entstehen alle neu erzeugten Welten aus berechneten Flussgebieten (`WorldList.CurrentGeneration`). Schon
bekannte Welten behalten ihre Regeln (`gen` in `user://worlds.cfg`). Wer jetzt noch etwas an der Lage von Gelände, Orten oder
Wegen ändert, verschiebt sie auch in begonnenen Welten: Das braucht eine neue Generation. Regeln:
[Generierungsregeln.md](Generierungsregeln.md).

**Orte**:
- **Dörfer** (`VillageManager.ComputeSpaced`): 14 Versuche je Zelle, die Hälfte davon rückt ans nächste Seeufer. Gewählt wird
  der flachste Platz, am liebsten am See. Den Abstand von 80 Kacheln sichert ein fester Rang der Zellen (Muster 2 × 2): Jede
  Zelle richtet sich nur nach Nachbarn mit kleinerem Rang. So hängt die Lage nicht davon ab, wohin man zuerst läuft.
- **Gräber** (`TombManager.ComputeAtVillage`, `FerryRoute.PlanFrom`): Die Grabinsel entsteht vor dem Steg eines Seedorfs.
  Dorf, Fahrrinne und Insel liegen in derselben Grabzelle. Zusätzliche Fährdörfer gibt es nicht mehr.
- **Legendäre Schmieden** (`ForgeManager.TryRange`): nur im Inneren großer Gebirgszüge, ab Höhe 480, abseits von Wasser und Lava.

**Wege und Übergänge**:
- Die Wegsuche (`RoadMap.Leap`) darf geradeaus über Flüsse und Lavaströme springen, nur waagerecht oder senkrecht und nur auf
  jeder vierten Rasterlinie. So teilen sich Wege eine Brücke. Furten durch Flüsse sind teuer, Furten durch Bäche nicht.
- Übergänge abseits der Wege kommen aus `BasinMap.Crossings`: überall, wo `Basin.Open` eine Lavazelle öffnet. An ihren Enden
  bleibt immer ein Fleck fester Boden (`Landing`).
- `Crossing.Resolve` legt die genaue Lage am gezeichneten Ufer fest und wählt Flussbrücke, Steinbrücke oder Trittsteine.
  `WorldArtLayer.BuildChunk` baut sie, die Uferkante spart sie aus (`WaterMap.AddPassage`).
- `Crossing.Hop`: Figuren und Gegner springen von Stein zu Stein; wer anhält, rückt auf den nächsten Stein.
- Grafik: `Tools/WorldArt/CrossingGen.cs`, `Export-CrossingSprites.ps1` → `Assets/World/Crossings`.

- `Generation.Basin` berechnet ein Flussgebiet in Zellen zu 4 Kacheln (rund 0,3 s). `BasinStore` hält bis zu 30 davon und rechnet
  im Hintergrund voraus, was im Umkreis von etwa 1.000 Kacheln fehlt (`MapGenerator._Process` → `BasinMap.Prepare`).
- `Generation.BasinMap` übersetzt Zellen in Kacheln: weiche Biomgrenzen, Flüsse, Wasserläufe und Lava als geschwungene Linien.
  Neue Biome dafür: `Shallows` (begehbar), `Lava` (sperrt, Kollision wie Wasser: `WaterMap.Blocks`), `CooledLava`.
- **Bäche** sind in den Daten rund 1,5 Kacheln breit (`Shallows`), gezeichnet werden sie viel schmaler: `BasinMap.BrookField` liefert
  den Abstand zum Ufer, er reist im Alphakanal der Geländetextur mit (`WorldGround.gdshader`, `brookAt`). Die Kachel selbst
  bekommt im Bodenbild das Biom daneben (`BasinMap.Ground`). Das ist reine Grafik, Orte und Wege hängen nicht daran.
- `TerrainMap`: Die Grundform ist direkt `Basin.Height`, das Biom folgt der Höhe statt umgekehrt.
- Bodenbild: Weit vom Ursprung reicht die Genauigkeit der Grafikkarte nicht für das Rauschen (Streifen). In neuen Welten
  wiederholt es sich deshalb alle 289 Zellen, gleich in `WorldGround.gdshader` (`hash`) und `WaterMap.Hash`.

## Dateien

| Datei | Inhalt |
|---|---|
| `Scripts/World/Terrain/TerrainMap.cs` | Höhe, Felskuppen, Wände samt Kollision, Felskessel, Lichtungen |
| `Scripts/World/Terrain/RoadMap.cs` | welche Dörfer verbunden sind, Wegsuche |
| `Scripts/World/Terrain/TerrainCheck.cs` | Prüfmodus (Kommandozeile) |
| `Scripts/World/WorldArt/WorldArtLayer.cs` | Bewuchs und Dichten (`BiomeObjects`, `MountainObjects`, `BuildChunk`), Daten an den Shader |
| `Shaders/WorldGround.gdshader` | Höhenstufen, Licht und Schatten, Felswände, Wege |
| `Shaders/HeightFog.gdshaderinc` | Gelände lesen, Nebel in der Tiefe (Boden, Bewuchs, Schatten) |
| `Scripts/CoopCamera.cs` | Höhe der Gruppe (`Altitude`), Zoom nach Höhe (`HeightZoom`) |

## Wie es funktioniert

**Höhe in Bildkoordinaten.** Begehbare Hänge verdecken nie etwas. Deshalb speichert `TerrainMap` die Höhe direkt für den
Bildpunkt, an dem man den Boden sieht. Figuren, Gegner, Geschosse und Beute laufen weiter auf der flachen Ebene; niemand
muss die Höhe kennen. Eine senkrechte Wand fällt im Bild um 1 px je px – ein Durchlauf von Nord nach Süd begrenzt das
Gefälle darauf und macht so aus jeder Stufe eine richtig hohe Wand.

**Grundform.** Anteil der Gebirgskacheln in der Umgebung, weich gemittelt (Gitter von 4 Kacheln). Nur das Rohbiom wird
gebraucht, also hängt nichts davon ab, was schon geladen ist.

**Hügel** (`Rolling`) kommen erst im Chunk dazu. `BaseHeight` kennt sie absichtlich nicht: Wege, Schmieden, Zoom und Nebel
hängen nur von der Grundform ab, Orte in bestehenden Welten verschieben sich also nicht. Chunks ohne Gebirge haben nie Wände.

**Kanten.** Alles, was sperrt, sieht gleich aus: heller Grat oben, dunkle Wand mit Schichten, schwarze Linie und Schattensaum
am Fuß. Risse im Boden sind deshalb nur schwach gezeichnet.

**Zoom und Nebel.** Zoom ab Höhe 150, bei 420 auf 75 %. Nebel erst ab Höhe 250 der Gruppe, voll ab 400; dann verschwindet, was
etwa 70 bis 220 tiefer liegt, dazu ziehende Bänke. Gegner, Geschosse, Beute und Gebäude bleiben klar.

**Ruhezonen.** Um Dörfer, Wege, Verstecke, Türme, Horte und Schmieden laufen Felskuppen aus (`Calm`).

**Wege.** Zwei Dörfer sind verbunden, wenn kein gemeinsamer Nachbar näher an beiden liegt. A* auf einem 128-px-Raster, der
Weg bleibt in den Zellen seiner beiden Dörfer. Steht ein Versteck, Turm, Hort oder eine Schmiede im Weg, wird neu gesucht.

**Laden.** `Prepare` rechnet je Bild höchstens einen Weg oder Chunk voraus.

**Shader.** Je Chunk eine Lage in einem Texturstapel (10 × 10 Plätze, reihum benutzt): R Höhe/1024, G Wegnähe, B Fels,
A Gelände vorhanden. 32 Bit je Kanal, mit 16 Bit werden Hänge streifig. Lagennummer mit `mod`, nicht `%` (bei negativen
Zahlen undefiniert).

**Beim Ändern gemeinsam anpassen:** Höhenstufen (`TreeLine`, `ShrubLine`), Wandgrenzen (`Steep` ↔ `wallKind`) und
`RoadFree` stehen in C# und im Shader.

## Höhenwirkung: Was die Geländeprobe besser konnte

Stand 31.12.2026. Die gelöschte Geländeprobe vermittelte Höhe deutlich stärker als das Hauptspiel. Dieser Abschnitt hält
fest, woran das lag. Er beruht auf einem Vergleich des Codes, nicht auf Bildern aus beiden Versionen.

**Probe wiederherstellen:**
- `git checkout probe/gebirge-begehbar`: letzter Stand mit begehbaren Bergen und Dorfwegen (`f6ebfdb`).
- `git checkout probe/gebirge-massiv`: frühere Version mit Massiven und eingeschnittenen Pässen (`3b92f9c`).
- Gestartet wird die Szene `Scenes/Probe/MountainProbe.tscn`. Technik und Entscheidungen stehen in [Gebirge_Technik.md](Gebirge_Technik.md).

Die Unterschiede, nach vermuteter Wirkung geordnet:

1. **Projektion (Hauptgrund).**
   - **Probe:** Die Höhenkarte liegt am Boden. Der Shader zeichnet jeden Punkt um seine Höhe nach oben versetzt (Raymarch, `s = p + h·(0, −1)`).
     - Hänge, die nach Süden zur Kamera zeigen, werden im Bild gestreckt und hell.
     - Hänge, die nach Norden abfallen, werden zu schmalen, dunklen Streifen gestaucht.
     - Ein Berg wirkt so wie ein Körper, der aufragt.
   - **Hauptspiel:** Die Höhe steht direkt im Bildpunkt. Vorder- und Rückseite eines Bergs sind im Bild gleich breit, Höhe erkennt man nur an Licht und Schatten. Das wirkt wie eine schattierte Reliefkarte. Echte Bildhöhe haben nur die Felswände, durch den Durchlauf von Nord nach Süd mit `Fall`.
   - **Möglicher Weg:** Die Projektion beim Bau eines Chunks auf der CPU nachholen.
     - Pro Spalte die Grundhöhe von Nord nach Süd ablaufen und die Bildzeilen gestreckt oder gestaucht schreiben: `s.y = p.y − h(p)`; wo `s.y` zurückläuft, ist der Boden verdeckt.
     - Figuren, Geschosse und Beute bleiben auf der flachen Ebene, für sie ändert sich nichts.
     - Der vorhandene Durchlauf von Nord nach Süd ist schon der Sonderfall für Wände.
     - Ein größerer Vorlauf nach Norden (`North`) ist nötig, weil hohe Punkte weiter ins Bild ragen.
     - Wege und Orte sollten an der Grundform hängen bleiben, damit bestehende Welten stimmen.
2. **Höhenmaßstab und Form.**
   - **Probe:** Gipfel bis etwa 1100 px, Bereiche auf 200–600 px, dazu ein Rauschen mit Gratlinien (`FastNoiseLite`, Ridged-Fractal, 4–5 Oktaven) für scharfe Grate und Rinnen.
   - **Hauptspiel:** Gipfel um 480 px, die Grundform ist weich gemittelt. Das ergibt breite, runde Kuppen mit flachen Hängen und wenig Kontrast im Licht.
3. **Felsbänder als Höhenlinien.**
   - **Probe:** Auf jeder Felsfläche alle 46 px Welthöhe ein dunkles Band (`fract(t / 46)`, leicht verbogen). Man kann die Höhe ablesen.
   - **Hauptspiel:** Bänder gibt es nur in Wänden.
4. **Dunst nach Entfernung, immer.**
   - **Probe:** Ab etwa 1100 px Abstand verblasst das Gelände (voll bei 3400 px). Was tiefer liegt als die Figur, verblasst schon ab 20 px Höhenunterschied (`mt_fog`). Auch vom Tal aus wirken Berge dadurch fern und groß.
   - **Hauptspiel:** Nebel erst, wenn die Gruppe höher als 250 steht.
5. **Verdeckung hinter Graten.**
   - **Probe:** Bäume, Gegner und Orte hinter einem Kamm verschwinden. Die eigene Figur erscheint als Silhouette, dazu der Sichtbereich mit Schnitt auf Figurenhöhe.
   - **Hauptspiel:** Verdeckt wird nur durch Wände. Das folgt aus Punkt 1.
6. **Kleineres:**
   - Nordhänge kälter: Baum- und Schneegrenze lagen dort bis zu 140 bzw. 210 px tiefer (Massiv-Version).
   - Oben kühle Felsfarben (Kühlgrau).
   - Aussichtspunkte, an denen die Kamera einen tief liegenden, erreichbaren Ort ins Bild nimmt.

Schlagschatten, Mulden-Abdunkelung, Wolkenschatten und Zoom nach Höhe hat das Hauptspiel ebenfalls.

**Empfohlene Reihenfolge:**
1. Punkt 1 an einer festen Stelle mit Vorher-Nachher-Bild erproben.
2. Reicht das nicht, Punkt 4 (wenig Aufwand) und Punkt 3 dazunehmen.
3. Ändert sich die Lage von Gelände oder Orten, braucht es eine neue Generation (siehe oben).

## Prüfen

Der Start einer Runde löscht einen offenen Spielstand. Deshalb **immer** mit umgebogenem Benutzerordner (PowerShell):

```
$env:APPDATA = "C:\Temp\SurvivorTest"   # nur in diesem Fenster
Godot_console.exe --headless --path . res://Scenes/World/GameWorld.tscn -- --terrain-check --seed=7 --walk
```

| Option | Wirkung |
|---|---|
| (keine) | begehbarer und erreichbarer Anteil je Biom, Wege, Schmieden samt Zugang, Rechenzeiten |
| `--places` | misst Dorfabstände, Gräber und Überfahrten; `--places=rueckwaerts` fragt in umgekehrter Reihenfolge (die Prüfsumme muss gleich bleiben) |
| `--ranges` | sucht Schmieden in den drei nächsten großen Gebirgszügen, `--forges=12` prüft den Zugang zu so vielen |
| `--crossings[=10]` | überquert Brücken, Steinbrücken und Trittsteine in beiden Richtungen (so viele je Art) und prüft ihren Anschluss |
| `--walk` | läuft alle Wege der Umgebung ab und meldet Hindernisse |
| `--gen=N` | Regeln einer bestimmten Generation erproben (ohne Angabe: die der Welt, neue Welten 4). Ab 4 prüft das Spiel Läufe in Startnähe und den nächsten vulkanischen und vereisten Gebirgszug |
| `--only=Fluss,Lava` | nur Messorte, deren Name so beginnt |
| `--ride[=30]` | rennt 900 Bilder geradeaus (px je Bild, sonst 9), misst Ruckler und nennt, was dabei entstand |
| `--fight` | prüft, ob Gegner durch das Gelände zur Figur finden |
| `--forge=<Ordner>` | Bildreihe der nächsten Legendären Schmiede: Ruhe, schlafend, Schmiede-Effekt |
| `--shots=Ordner` | Bilder (ohne `--headless`) |
