# Gelände im Hauptspiel: Berge, Dichte, Wege

Stand: Generation 5 (seit 02.01.2027, Schrägansicht). Ältere Welten waren Testwelten und werden gelöscht. Das Zielbild
steht in [Gelaende_Zielbild.md](Gelaende_Zielbild.md), die Lageregeln stehen in [Generierungsregeln.md](Generierungsregeln.md).

## Was entsteht

- **Berge:** begehbare Hänge mit Bergwald (bis Höhe 150), dann Sträucher (bis 250), dann Geröll und Fels. Schnee liegt ab
  etwa 680. Im Gebirge wechseln Kämme mit Gipfeln und Sätteln (`BasinWorld.Crests`). Fast jedes Gebirge hat ein
  unbegehbares **Massiv**, das bis 1.200 aufragt (`BasinWorld.CoreShape`). Pässe entstehen zwischen den Massiven.
- **Flachland:** wirklich flach, dazwischen seltene Hügel von 150 bis 300, manche als Tafelberg mit Felsabbruch
  (`BasinWorld.HillShape`). Ufer, Sümpfe, Dörfer und andere Orte bleiben flach (Ruhezonen).
- **Tunnel:** Jedes ringsum eingeschlossene Tal bekommt einen Gang durch den Fels (`TunnelMap`).
- **Begehbar** heißt: Eine Figur mit Radius 14 kann dort stehen. Das gilt für etwa 90 % der Wiese und 70 % des Waldes, im
  Gebirge für 30 bis 50 %, weil die Massive sperren. Büsche haben Kollision, Schilf nicht.
- **Wiese, Hochweide, Nasswiese:** überwiegend Büsche in lockeren Gruppen, sehr wenige Bäume, hin und wieder ein Fels.
- **Wald:** Bäume, Büsche, einzelne Felsen und kleine Lichtungen (gut drei Viertel der Zellen zu 1050 px haben eine).
  Bäume sind 25 % größer als früher.
- **Wege** verbinden benachbarte Dörfer von Tor zu Tor. Sie meiden Wasser und Höhenmeter und nehmen den niedrigsten
  Übergang über einen Kamm. Auf voller Breite bleiben sie frei. Ist kein trockener Weg möglich, gibt es keinen.
- **Dörfer:** Bergdörfer liegen im Talgrund. Die Form (Straßen-, Haufen- oder Runddorf) richtet sich nach dem Gelände.
  Dorfplatz und Häuser stehen auf Terrassen.
- **Legendäre Schmieden** liegen in einem nach Süden offenen Felskessel im Inneren großer Gebirgszüge, ab Höhe 480.
  Dorthin führt absichtlich kein Weg.

## Weltgenerierung

Alle Welten entstehen aus berechneten Flussgebieten. Jede Welt merkt sich ihre Generation (`WorldList.CurrentGeneration`,
`gen` in `user://worlds.cfg`); der Code kennt nur Generation 5. Ändert sich die Lage von Gelände, Orten oder Wegen,
verschiebt das auch begonnene Welten. Dafür braucht es eine neue Generation (`WorldList.Generation(seed)` unterscheidet sie). Aussehen und Verhalten sind frei änderbar. Prüfen mit
`--places` (Zeilen `BERGDOERFER` und `BERGWEG`).

**Schrägansicht.** Die Spiellogik bleibt flach: Positionen, Kollision und Wegsuche rechnen am Boden. Gezeichnet wird
parallel schräg von oben, `s = p − (0, h)`.
- **Gelände:** `TerrainMap.ComputeProjected` rechnet je Chunk die Bodenhöhe. Daraus entstehen die sichtbare Höhe je Bildpunkt
  (`terrain_tex`) und die Daten am Bodenpunkt (`ground_tex`: Höhe, Weg, Fels, Bach, gleiche Fächer). Wände und Begehbarkeit
  kommen aus der Bodensteigung oder aus der Massivform (`CoreSolid`). Dazu gehören Terrassen für Dorfplatz und Häuser
  (`Terraces`/`Pad`) und Tunnelboden (`Floor`).
- **Figuren und Objekte:** `Elevation` (Node in der Spielwelt) gibt allem in der Spielwelt das Material `WorldSprite` bzw.
  `WorldSpriteAdd` und stellt die Instanz-Werte `lift_mode`/`lift_foot` ein. Dabei gilt:
  - Modus 1: Figuren werden am Fuß gehoben.
  - Modus 2: Flieger schweben und sind nie verdeckt.
  - Modus 3: Flächen werden je Ecke gehoben.
  
  `Lift.gdshaderinc` hebt im Vertex-Shader. Ist eine Figur verdeckt, zeichnet es ihre Silhouette. Um jeden Spieler liegt der
  durchsichtige Kreis mit Schnitt (`see_foot`, `see_at`). Wichtig: Jedes gehobene Element bekommt ein erweitertes
  Prüfrechteck (`CanvasItemSetCustomRect`), sonst verwirft Godot es hoch oben als „außerhalb des Bildes“.
- **Boden:** `WorldGround.gdshader` bestimmt das Biom am Bodenpunkt. Das Licht kommt aus der Bodensteigung, Schlagschatten
  fallen Richtung Sonne.
  - Felsbild wie die Probe: Schichten alle 46 Höhe nur an Wänden, auf Kuppen Geröll, oben kühles Grau, Schnee.
  - Wasserfälle an Stufen im Wasser.
  - Tunnelportal und Tunnelgang mit Fackelschein im Sichtkreis.
- **Tunnel:** `TunnelMap` sucht je Block von 32 Flussgebietszellen eingeschlossene Täler (5 bis 700 Zellen). Für jedes sucht
  es den kürzesten geraden Gang (höchstens 28 Zellen) nach draußen. Seeds 3, 7, 11: 3 bis 4 Tunnel im Umkreis 120.000.
- **Gegner:** `TerrainNav` ist ein grobes Wegfeld (256 px) über die Weltgegend. Es übernimmt, wenn das feine `NavField` keine
  Richtung hat. Der Spawner wählt nur erreichbare Orte außerhalb des Bildes mit höchstens 2.000 px Weg. Entfernt werden
  außerhalb des Bildes:
  - Gegner mit einem Weg über 2.800 px,
  - festsitzende Gegner (6 s kaum bewegt, weit vom Spieler).
- **Sonst:**
  - `Lookouts`: Aussichtspunkte mit Steinmann. Die Kamera zoomt langsam heraus, wenn alle Spieler dort stehen.
  - Dunst nach Entfernung und Talnebel unter dem tiefsten Spieler (`WorldArtLayer.UpdateHaze`).
  - Bergauf abseits der Wege bis 20 % langsamer (`Elevation.SlopeFactor`).
  - Bäume 25 % größer.
  - Reliefkarte (`Minimap.Shade`).
  - Dorfform aus dem Gelände (`VillageManager.PlanFromTerrain`).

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
  Eigene Biome dafür: `Shallows` (begehbar), `Lava` (sperrt, Kollision wie Wasser: `WaterMap.Blocks`), `CooledLava`.
- **Bäche** sind in den Daten rund 1,5 Kacheln breit (`Shallows`), gezeichnet werden sie viel schmaler: `BasinMap.BrookField` liefert
  den Abstand zum Ufer, er reist im Alphakanal der Geländetextur mit (`WorldGround.gdshader`, `brookAt`). Die Kachel selbst
  bekommt im Bodenbild das Biom daneben (`BasinMap.Ground`). Das ist reine Grafik, Orte und Wege hängen nicht daran.
- Bodenbild: Weit vom Ursprung reicht die Genauigkeit der Grafikkarte nicht für das Rauschen (Streifen). Deshalb
  wiederholt es sich alle 289 Zellen, gleich in `WorldGround.gdshader` (`hash`) und `WaterMap.Hash`.

## Dateien

| Datei | Inhalt |
|---|---|
| `Scripts/World/Terrain/TerrainMap.cs` | Bodenhöhe, Projektion, Wände samt Kollision, Terrassen, Tunnelboden, Felskessel, Lichtungen |
| `Scripts/World/Terrain/RoadMap.cs` | welche Dörfer verbunden sind, Wegsuche |
| `Scripts/World/Terrain/TerrainCheck.cs` | Prüfmodus (Kommandozeile) |
| `Scripts/World/WorldArt/WorldArtLayer.cs` | Bewuchs und Dichten (`BiomeObjects`, `MountainObjects`, `BuildChunk`), Daten an den Shader |
| `Shaders/WorldGround.gdshader` | Höhenstufen, Licht und Schatten, Felsbild, Wege, Wasserfälle, Tunnel, Sichtkreis |
| `Shaders/HeightFog.gdshaderinc` | Gelände lesen, Dunst und Talnebel (Boden, Bewuchs, Schatten) |
| `Scripts/CoopCamera.cs` | folgt den gezeichneten Figuren, Aussichtspunkt-Zoom (`HeightZoom`) |
| `Scripts/World/Terrain/Elevation.cs` | Höhenversatz für Figuren und Objekte, Sichtkreis, Tempo am Hang |
| `Scripts/World/Terrain/TunnelMap.cs` | Tunnel aus eingeschlossenen Tälern |
| `Scripts/World/Terrain/Lookouts.cs` | Aussichtspunkte (Pässe, Kuppen) mit Steinmann |
| `Scripts/Combat/TerrainNav.cs` | grobes Wegfeld, Weglänge für Spawn, abgeschnittene/festsitzende Gegner |
| `Shaders/Lift.gdshaderinc` | Heben, Silhouette, Sichtkreis, Bodenhöhe (`ground_tex`) |

## Wie es funktioniert

**Grundform.** Die Höhe ist direkt `Basin.Height` samt Massiven und Hügeln. Das Biom folgt der Höhe.
`TerrainMap.ComputeProjected` rechnet daraus je Chunk die Bodenhöhe und die sichtbare Höhe je Bildpunkt. Was hinter einem
Kamm liegt, ist verdeckt.

**Kanten.** Alles, was sperrt, sieht gleich aus: heller Grat oben, dunkle Wand mit Felsbändern, dunkle Linie am Fuß. Risse
im Boden sind deshalb nur schwach gezeichnet.

**Zoom und Nebel.** Es gibt keinen Zoom nach Höhe, nur den Aussichtspunkt-Zoom (`CoopCamera`, `Lookouts`). Dunst nach
Entfernung gibt es immer. Talnebel liegt nur über dem, was tiefer ist als der tiefste Spieler, dazu ziehende Bänke. Gegner,
Geschosse und Beute bleiben klar.

**Ruhezonen.** Um Dörfer, Wege, Verstecke, Türme, Horte und Schmieden laufen Massive und Hügel aus (`Calm`, `Quiet`).

**Wege.** Zwei Dörfer sind verbunden, wenn kein gemeinsamer Nachbar näher an beiden liegt. A* auf einem 128-px-Raster, der
Weg bleibt in den Zellen seiner beiden Dörfer. Steht ein Versteck, Turm, Hort oder eine Schmiede im Weg, wird neu gesucht.

**Laden.** `Prepare` rechnet je Bild höchstens einen Weg oder Chunk voraus.

**Shader.** Je Chunk eine Lage in einem Texturstapel (10 × 10 Plätze, reihum benutzt): R Höhe/1024, G Wegnähe, B Fels,
A Gelände vorhanden. 32 Bit je Kanal, mit 16 Bit werden Hänge streifig. Lagennummer mit `mod`, nicht `%` (bei negativen
Zahlen undefiniert). Der Stapel ist schon ein Ring, eine eigene Ringtextur braucht es nicht. R ist die sichtbare Höhe
am Bildpunkt (`terrain_tex`). Dazu kommt ein zweiter Stapel `ground_tex` mit den Werten am Bodenpunkt. Sein B-Kanal trägt 2 an Felswänden und 10 + Gangboden/256 in Tunneln.
Vorlauf nach Süden: `TerrainMap.South` (164 Texel, so hoch kann Boden ins Bild ragen).

**Beim Ändern gemeinsam anpassen:** Höhenstufen (`TreeLine`, `ShrubLine`), die Kodierung im B-Kanal von `ground_tex` und
`RoadFree` stehen in C# und im Shader.

## Höhenwirkung: Was die Geländeprobe besser konnte

Ein Vergleich vom 31.12.2026 ergab, warum die gelöschte Geländeprobe Höhe stärker vermittelte als das Hauptspiel:
Projektion, größerer Höhenmaßstab, Felsbänder, Dunst nach Entfernung, Verdeckung hinter Graten, kühle Felsfarben und
Aussichtspunkte. Alle diese Punkte sind seit Generation 5 umgesetzt (siehe oben und [Gelaende_Zielbild.md](Gelaende_Zielbild.md)).

**Probe wiederherstellen** (zum Vergleich):
- `git checkout probe/gebirge-begehbar`: letzter Stand mit begehbaren Bergen und Dorfwegen (`f6ebfdb`).
- `git checkout probe/gebirge-massiv`: frühere Version mit Massiven und eingeschnittenen Pässen (`3b92f9c`).
- Gestartet wird die Szene `Scenes/Probe/MountainProbe.tscn`. Technik und Entscheidungen stehen in [Gebirge_Technik.md](Gebirge_Technik.md).

## Prüfen

Der Start einer Runde löscht einen offenen Spielstand. Deshalb **immer** mit umgebogenem Benutzerordner (PowerShell):

```
$env:APPDATA = "C:\Temp\SurvivorTest"   # nur in diesem Fenster
Godot_console.exe --headless --path . res://Scenes/World/GameWorld.tscn -- --terrain-check --seed=7 --walk
```

| Option | Wirkung |
|---|---|
| (keine) | begehbarer und erreichbarer Anteil je Biom, Wege, Schmieden samt Zugang, Rechenzeiten; Messorte an Läufen in Startnähe und im nächsten vulkanischen und vereisten Gebirgszug |
| `--places` | misst Dorfabstände, Gräber und Überfahrten; `--places=rueckwaerts` fragt in umgekehrter Reihenfolge (die Prüfsumme muss gleich bleiben) |
| `--ranges` | sucht Schmieden in den drei nächsten großen Gebirgszügen, `--forges=12` prüft den Zugang zu so vielen |
| `--crossings[=10]` | überquert Brücken, Steinbrücken und Trittsteine in beiden Richtungen (so viele je Art) und prüft ihren Anschluss |
| `--walk` | läuft alle Wege der Umgebung ab und meldet Hindernisse |
| `--only=Fluss,Lava` | nur Messorte, deren Name so beginnt (gilt für alle, auch Tunnel, Wege, Schmieden, Uferhorte). Dazu gibt es `Tunnel0a`/`Tunnel0m` … (Eingang im Tal, Mitte des Gangs), dazu die Zeile `TUNNEL` |
| `--punkte=x,y;x,y` | eigene Messorte `Punkt0`, `Punkt1` … (mit `--only=Punkt` nur diese), etwa für Bilder an einer Stelle aus der `BERGWEG`-Zeile |
| `--ride[=30]` | rennt 900 Bilder geradeaus (px je Bild, sonst 9), misst Ruckler und nennt, was dabei entstand |
| `--fight` | prüft, ob Gegner durch das Gelände zur Figur finden |
| `--forge=<Ordner>` | Bildreihe der nächsten Legendären Schmiede: Ruhe, schlafend, Schmiede-Effekt |
| `--shots=Ordner` | Bilder (ohne `--headless`) |
