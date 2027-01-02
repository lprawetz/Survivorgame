# Zielbild Gelände

Stand 02.01.2027. Dieses Dokument hält die Vision fest, nach der das Gelände als Ganzes umgebaut wird. Einzelne
Umsetzungsschritte richten sich danach, nicht umgekehrt. Vorbilder sind die beiden Geländeproben
(`probe/gebirge-begehbar` und `probe/gebirge-massiv`, siehe [Gebirge_Technik.md](Gebirge_Technik.md)).

## Grundsätze

1. **Keine Miniaturen:** Jede Steigung überragt die Figur (etwa 64 px) deutlich.
2. **Wie in der Natur:** flächige Hänge, die weitgehend begehbar sind, und unbegehbare Felswände und Gipfel. Manchmal
   führt ein Pass hindurch, manchmal läuft dort ein Weg.
3. **Gewaltige Berge:** Berge überragen die Figur um ein Vielfaches. Man kann hinter sie laufen, sie verdecken Gelände.
4. **Passende Projektion** für all das.

## Darstellung

| Thema | Entscheidung |
|---|---|
| Projektion | Schrägsicht 1 : 1 wie in den Proben: Ein Punkt der Höhe h erscheint h px weiter oben. Keine Parallaxe. |
| Figuren und Objekte | Spieler, Gegner, Geschosse, Beute, Effekte, Bewuchs und Gebäude werden um die Bodenhöhe nach oben versetzt gezeichnet. Die Spiellogik bleibt auf der flachen Ebene. |
| Verdeckung | Gelände verdeckt, was dahinter liegt. |
| Verdeckte Gegner, Geschosse, Beute | erscheinen als **Silhouette** durch den Berg hindurch |
| Eigene Figur | **Durchsichtiger Kreis** um jede Figur (im Koop je Spieler einer), mit Schnitt auf Figurenhöhe. Durchsichtig wird nur, was die Figur verdeckt. |
| Fels | wie die Probe: Felsbänder als Höhenlinien (etwa alle 46 Höhe), oben kühlgrau, Schnee an den Gipfeln |
| Zoom | **kein Herauszoomen nach Höhe** (im Koop unfair). Der Koop-Zoom nach Abstand bleibt. |
| Aussichtspunkte | auf Pässen und Kuppen, erkennbar an einer kleinen Markierung (z. B. Steinmann). Die Kamera zoomt langsam heraus, aber nur wenn **alle** Spieler dort versammelt sind (im Koop). |
| Dunst | **immer leichter Dunst nach Entfernung**, unabhängig von den Spielern: Fernes wird blasser, Berge am Bildrand wirken fern und groß |
| Talnebel | Im Nebel liegt nur, was **tiefer als alle Spieler** liegt. Solange einer unten ist, bleibt das Tal klar; sind alle oben, verschwindet es im Dunst. Dazu ziehende Nebelbänke. Gegner, Geschosse und Beute bleiben klar. |
| Verdeckte Orte | **erlaubt**, auch direkt nördlich hoher Kämme („Dorf im Schatten des Berges“). Von außen bleiben sie verdeckt (Dächer oder Rauch schauen hervor). Betritt ein Spieler den Ort, wird das verdeckende Gelände über der ganzen Fläche langsam zu etwa 75 % durchsichtig, mit weichem Rand und Schnitt. Gilt für Dörfer, Arenen und andere Orte. Rückfall, falls es im Bild falsch wirkt: keine Orte direkt nördlich hoher Kämme. |

## Gelände

| Thema | Entscheidung |
|---|---|
| Begehbare Berge | wie `probe/gebirge-begehbar`: flächige Hänge, Wald → Sträucher → Geröll, fast überall begehbar, zugewachsen |
| Unbegehbare Massive | wuchtig wie `probe/gebirge-massiv`, Gipfel **bis etwa 1.200** (knapp 20 Figuren), spitz und felsig |
| Verteilung der Massive | **Fast jedes Gebirge** hat eines, nur etwa 5 % haben keines. Der Kern liegt **nicht immer in der Mitte**. Möglich sind auch: eine Felswand am Rand, die geradewegs zu einem Gipfel hinaufführt, während die andere Seite begehbar ansteigt; mehrere Gipfel mit begehbarem Gelände dazwischen. |
| Pässe | entstehen aus dem Gelände, als Sattel oder Tal zwischen Massiven. **Nichts wird in den Fels gefräst.** Manche Pässe nutzt ein Weg, andere muss man selbst finden. |
| Kämme | Grate mit Gipfeln und Sätteln im Wechsel. Wege nehmen den niedrigsten Übergang, Bergdörfer liegen im Talgrund (Generation 5, siehe [Generierungsregeln.md](Generierungsregeln.md)). |
| Flachland | Hügel und Kuppen **größer (150 bis 300), aber seltener**, gelegentlich mit schroffem, unpassierbarem Felsabbruch. Dazwischen wirklich flaches Land. |
| Tempo | bergauf abseits der Wege **bis zu 20 % langsamer**, bergab und auf Wegen nicht |
| Welten | **nur neue Welten** (Generation 5). Bestehende Welten behalten ihre Regeln. |
| Wasserfälle | wo ein Bach über eine Felsstufe fällt |
| Dörfer | **Umriss aus dem Gelände:** Baumaske (flach genug, kein Wasser, kein Fels), zusammenhängende Fläche um die Mitte, geglättet. Langgestreckt → Straßendorf, kompakt und flach → Haufen- oder Runddorf, am Hang → **Hangdorf** (Häuser in Reihen entlang der Höhenlinien). Eingeebnet wird nur im Kleinen: **Terrasse je Haus** und für den Dorfplatz, mit Stützmauer oder Böschung zur Talseite. Mauer und Ruhezone folgen dem Umriss, an steilen Seiten oder am Wasser darf die Mauer fehlen. |
| Maßstab | feste Kette **Figur 1 : Baum etwa 4 : Hügel 2 bis 3 : Massiv bis 12 bis 13** (Figur rund 95 px, Bäume etwa 25 % größer als heute, rund 380 px). Größere Bäume nur, wenn die Massive mitwachsen. |
| Bäume | verdecken wie Fels, im Kreis um die Figur durchsichtig; verdeckte Gegner zeigen auch hinter Bäumen ihre Silhouette |

## Gegner und Welt

| Thema | Entscheidung |
|---|---|
| Spawnen | nur auf Boden, der vom Spieler aus erreichbar ist, und außerhalb des sichtbaren Bildausschnitts (der durch die Projektion ein anderer Bodenbereich ist als heute). Nie in Massiven, nie auf unerreichbarem Fels, nie sichtbar hinter einem Kamm. |
| Fliegende Gegner, Skarnyx | halten eine Flughöhe über dem Gelände, werfen einen Schatten auf den Boden, werden nie verdeckt |
| Wegfindung (alle Gegner) | **zwei Stufen:** grobes Feld für das Gelände (256-px-Zellen, etwa 25.000 px Umkreis, nur Massive, Felswände, Wasser; neu nur beim Wechsel der groben Zelle) und feines Feld wie heute (`NavField`, Häuser, Bäume, Felsen). Bosse nutzen beide außer beim Sturmangriff, Flieger keines. |
| Spawnen nach Weglänge | Gegner entstehen nur, wo ihr Weg zum Spieler im groben Feld höchstens etwa 2.000 px lang ist. Gegner mit zu langem Weg (Spieler über einen Pass entkommen) werden außerhalb des Bildes versetzt oder ersetzt. |
| Tunnel | Öffnung in der Felswand, dunkler Gang mit Fackellicht im durchsichtigen Kreis, kein Szenenwechsel; für Gegner ein Korridor. **Garantie:** Jedes ringsum eingeschlossene Tal bekommt einen Tunnel. **Versteckte Dörfer** nur durch eine Höhle erreichbar, mit subtilen Hinweisen (Fackelschein, Rauch, Trampelpfad). Höhlen mit Innenleben: später (TODO). |
| Karte | Relief mit Schattierung; Massive, Pässe und Aussichtspunkte erkennbar, sobald aufgedeckt |
| Projektion | **keine echte Perspektive** (Entscheidung 02.01.2027: Unruhe beim Laufen, im Koop wirkt der untere Spieler kleiner, Gegner im Tal schlechter lesbar, jedes Bild teurer) |

## Technischer Plan

- **Projektion beim Chunk-Bau** auf der CPU: Die Geländetextur enthält je Bildpunkt die sichtbare Höhe und damit die
  Bodenzeile der sichtbaren Oberfläche. So wissen Bodenbild und Figuren-Shader, was wovor liegt.
- **Ringtextur:** Der vorhandene Texturstapel ist schon ein Ring: 10 × 10 Plätze, die mit der Kamera reihum neu belegt
  werden (`mod`). Eine einzelne große 2D-Textur ließe sich im Kompatibilitäts-Renderer nicht stückweise aktualisieren
  (jeder neue Chunk hieße, 26 MB hochzuladen). Deshalb bleibt es beim Stapel; die Lagensuche kostet nur wenige
  Rechenschritte je Zugriff.
- **Höhenversatz für alle Figuren und Objekte** zentral: Jedes Zeichenobjekt in der Welt ohne eigenes Material bekommt
  beim Eintreten automatisch das gemeinsame Material (`Shaders/WorldSprite.gdshader`: Versatz um die Bodenhöhe am
  Ursprung, Verdeckung, Silhouette). Shader mit eigenem Material binden dieselbe Datei ein.
- **Vorlauf nach Süden** bis etwa 150 Texel (1.200 / 8). Das Laden muss dafür schneller werden als im Sichttest.
- **Begehbarkeit** nach der Steigung am Boden, nicht im Bild. Massive und Felsabbrüche sperren.
- **Geschosse:** Felswände halten sie auf (Vorschlag).
- **Zielen mit der Maus:** Bildpunkt → Boden über die Umkehrung der Projektion.
- **Rückstoß im Bogen** (TODO) nutzt denselben Versatz, nur mit zusätzlicher Flughöhe.

## Umsetzung (Arbeitsliste)

Reihenfolge der Arbeit; erledigte Punkte werden abgehakt. Geprüft und gezeigt wird das Ganze am Ende.

- [x] 1. Geländeerzeugung Generation 5: Bodenhöhe mit begehbaren Hängen, Massiven bis 1.200 (Verteilung wie oben),
      natürlichen Pässen, Flachlandhügeln 150 bis 300 mit Felsabbrüchen
- [x] 2. Projektion beim Chunk-Bau: Bodenhöhe → sichtbare Höhe je Bildpunkt; Begehbarkeit und Wände aus der Bodensteigung
- [x] 3. Bodenshader: liest Biom am Bodenpunkt, Felsbild wie die Probe, Licht auf projizierten Hängen
      (Feinschliff am Felsbild steht noch aus, siehe unten)
- [x] 4. Höhenversatz, Verdeckung und Silhouette für alle Figuren und Objekte (`WorldSprite`)
- [~] 5. Durchsichtiger Kreis je Spieler – fertig; „durchsichtige Orte beim Betreten“ nicht eigens, der Kreis übernimmt das
- [x] 6. Kamera folgt der gezeichneten Figur; Höhen-Zoom raus, Aussichtspunkte mit Steinmann
- [x] 7. Dunst nach Entfernung und Talnebel nach dem tiefsten Spieler
- [x] 8. Tempo am Hang (bergauf bis 20 % langsamer)
- [x] 9. Wegfindung in zwei Stufen, Spawnen nach Weglänge, Versetzen abgeschnittener Gegner, Bosse mit Wegfindung
      (dazu: festsitzende Gegner außerhalb des Bildes werden ersetzt)
- [x] 10. Fliegende Gegner: Flughöhe, Schatten, nie verdeckt
- [~] 11. Geschosse an Felswänden – fertig; Zielen mit der Maus entfällt (das Spiel zielt nur mit dem Stick)
- [x] 12. Bäume etwa 25 % größer
- [~] 13. Dörfer: Form aus dem Gelände (Straßen-, Haufen-, Rund-, Hangdorf) und Terrassen – fertig; Umriss als Baumaske
      und Mauer entlang des Umrisses fehlen noch (Kreis bleibt)
- [x] 14. Tunnel durch Massive, versteckte Dörfer
- [x] 15. Wasserfälle (an Stufen im Wasser, zur Kamera hin)
- [x] 16. Karte mit Relief
- [x] 17. Prüfung über Seeds 3, 7, 11; Doku (Gelaende.md, Generierungsregeln.md) nachgezogen

## Noch offen

- Wirkt das Tiefland vom Berg aus klein genug? (siehe Gespräch vom 02.01.2027: Perspektive)
- Ringtextur: entfällt. Die vorhandene Texture2DArray (10 × 10 Fächer, `terrain_tex`/`ground_tex`) arbeitet schon als Ring.
- Felsbild im Massiv: wirkt noch fleckig und sehr einheitlich hellgrau-blau (Eisgebirge); Feinschliff nach Sichtung im Spiel.
- Kurze Tunnel werden eher zu Schluchten: Wo das Massiv weniger als 110 über dem Gangboden aufragt, wird es bis zum Boden
  abgeschnitten. Die Kante des Schnitts sieht noch wie eine Platte aus.
- Dorfumriss als Baumaske und Mauer entlang des Umrisses (Punkt 13).
- Wege können noch durch Massive führen (die Wegsuche kennt die Massivform nicht).
- Gegner hinter Bäumen: keine eigene Silhouette. Stattdessen werden die Kronen ausgeblendet, und der Sichtkreis wirkt im
  Baum-Shader.
- Auf manchen Seeds erreichen nicht alle Gegner im Gebirge die Figur (Seed 3, Gebirge1: 17 von 24). Sie stehen auf
  Felsabsätzen, die nur das feine Wegfeld als abgetrennt erkennt. Im Spiel ersetzt sie der Aufräumgang, sobald sie außerhalb
  des Bildes sind.
