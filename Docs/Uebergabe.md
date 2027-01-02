# Übergabe: Stand vom 02.01.2027

Zum Weiterarbeiten auf einem anderen Rechner. Für Claude auf dem neuen Rechner: „Lies `Docs/Uebergabe.md`“.

- Offene Aufgaben: [TODO.md](TODO.md)
- Gelände, Vision und Arbeitsliste: [Gelaende_Zielbild.md](Gelaende_Zielbild.md) (zuerst lesen, bevor am Gelände gearbeitet wird)
- Regeln der Weltgenerierung: [Generierungsregeln.md](Generierungsregeln.md)
- Technik des Geländes: [Gelaende.md](Gelaende.md)

## Einrichten

1. Branch `feature/projektion-sichttest` holen (nach dem Zusammenführen: `main`).
2. Nötig sind **Godot 4.8 (.NET/Mono)** und das **.NET 10 SDK**.
3. `dotnet build` ausführen, danach das Projekt einmal im Editor öffnen. Das importiert Bilder und Töne, `.godot/` ist nicht im Repo.
4. Renderer ist GL Compatibility. Die Schrägansicht braucht
   `rendering/limits/global_shader_variables/buffer_size=1048576` in `project.godot`. Der Wert steht schon drin, ohne ihn
   meldet Godot „Too many instances using shader instance variables“.

**Spielstände sind nicht im Repo.** Sie liegen unter `%APPDATA%\Godot\app_userdata\Survivorgame`. Welten vor Generation 5
waren Testwelten und können gelöscht werden. Wer eine Welt mitnehmen will, kopiert bei geschlossenem Spiel:
- `game_save.json`, `worlds.cfg` und `settings.cfg`,
- falls vorhanden `session.json` (laufende Runde) und `world_*` (aufgedeckte Karte je Welt).

## Was dieser Branch bringt

**Generation 5 mit Schrägansicht**, umgesetzt als Ganzes nach dem Zielbild.
- **Darstellung:**
  - Das Gelände wird schräg von oben gezeichnet, ein Punkt der Höhe h liegt h px weiter oben.
  - Figuren und Objekte werden mitgehoben. Die Spiellogik bleibt flach.
  - Berge verdecken, was dahinter liegt. Verdeckte Gegner erscheinen als Silhouette, um jeden Spieler liegt ein
    durchsichtiger Kreis.
- **Gelände:**
  - Begehbare Hänge und unbegehbare Massive bis 1.200, Pässe zwischen den Massiven.
  - Seltene Flachlandhügel von 150 bis 300, auch als Tafelberge.
  - Tunnel in eingeschlossene Täler, Wasserfälle, Felsbild wie in der Geländeprobe.
- **Dörfer:** Form aus dem Gelände, Terrassen für Häuser und Dorfplatz, Bergdörfer im Tal.
- **Kamera und Sicht:** kein Zoom nach Höhe mehr, dafür Aussichtspunkte mit Steinmann. Dazu Dunst und Talnebel.
- **Gegner:**
  - Wegfindung in zwei Stufen, gespawnt wird nur auf erreichbarem Boden.
  - Abgeschnittene oder festsitzende Gegner werden ersetzt.
  - Flieger schweben mit Schatten.
- **Sonst:** bergauf bis 20 % langsamer, Bäume 25 % größer, Reliefkarte.

Einzelheiten und alle offenen Punkte stehen in der Arbeitsliste und unter „Noch offen“ in
[Gelaende_Zielbild.md](Gelaende_Zielbild.md).

## Wichtig beim Weiterbauen

- **Begonnene Welten nicht verschieben.** Jede Welt merkt sich ihre Generation (`WorldList`, `gen` in `worlds.cfg`).
  - Der Code kennt nur Generation 5. Die Zweige für die Testwelten 1–4 sind entfernt; solche Welten entstehen mit den
    aktuellen Regeln neu.
  - Wer später die Lage von Gelände, Orten oder Wegen ändert, braucht dafür eine neue Generation: `CurrentGeneration`
    erhöhen und die Regeln über `WorldList.Generation(seed)` unterscheiden.
  - Aussehen und Verhalten sind frei änderbar.
- **Gelände als Ganzes denken.** Am Gelände wird nach dem Zielbild gearbeitet, nicht in einzelnen Häppchen.
- **Geländeentschlüsse** immer gleich in `Generierungsregeln.md` eintragen, auch wenn sie erst geplant sind.
- **Todos:** Neues formlos in den „Eingang“ der TODO.md schreiben, Erledigtes löschen.
- **Technische Stolperfallen der Schrägansicht:**
  - Jedes gehobene Zeichenobjekt braucht ein erweitertes Prüfrechteck (`Elevation.Configure`, `CanvasItemSetCustomRect`),
    sonst verschwindet es hoch oben.
  - Eigene Shader für Objekte in der Welt binden `Shaders/Lift.gdshaderinc` ein, sonst bleiben sie flach.
  - Varyings lassen sich im Vertex-Shader nicht als `out`-Parameter übergeben, nur über lokale Variablen.
- **Entschieden:** Die Entfernung der großen Gebirge vom Start bleibt vorerst so. Der Drachenfriedhof kommt später, seine
  Spielmechanik ist offen.

## Prüfen

Ein Rundenstart verändert den Spielstand. Testläufe deshalb immer mit eigenem `APPDATA`. Die Skripte erledigen das (Git Bash):

```
export GODOT="/c/Pfad/zu/Godot_v4.8-stable_mono_win64_console.exe"
Tools/Pruefen/karte.sh 7 3 11                               # Kartenprobe ohne Fenster
Tools/Pruefen/welt.sh a 7 --places --only=Uferhort          # Dörfer, Gräber, Horte
Tools/Pruefen/welt.sh b 7 --shots --only=Gebirge,Tunnel     # Bilder von Gebirge und Tunneln
Tools/Pruefen/welt.sh c 3 --walk --fight                    # Wege ablaufen, Gegner im Gelände
```

Alle Optionen stehen in [Gelaende.md](Gelaende.md), Abschnitt „Prüfen“. Nützliche Seeds für Generation 5 sind 7, 3 und 11. Alle
drei haben Tunnel in der Nähe, Seed 3 zeigt im Gebirge Gegner auf Felsabsätzen.

## Noch nicht getestet

- Koop mit mehreren Spielenden in der Schrägansicht: durchsichtige Kreise, Talnebel, Aussichtspunkt-Zoom
- Mit echter Steuerung:
  - Tempo am Hang,
  - Tunnel zu Fuß durchqueren,
  - Aussichtspunkte erreichen.
- Fliegende Gegner und Skarnyx im Gebirge
- Wasserfälle im Bild (in den Aufnahmen war keine Stufe im Wasser dabei)
- Leistung auf schwächerer Hardware. Gemessen wurden im Mittel etwa 6,5 ms je Chunk für das Gelände.

## Bekannt

- Die offenen Punkte der Schrägansicht stehen in [Gelaende_Zielbild.md](Gelaende_Zielbild.md), Abschnitt „Noch offen“.
  Dazu gehören:
  - Felsbild im Eisgebirge noch fleckig,
  - Dorfumriss und Mauer,
  - Wege durch Massive,
  - kurze Tunnel als Schlucht.
- Einzelne Gegner bleiben an Ecken von Ufern und Lavarändern hängen (TODO „Gegner an Uferecken“).
- Ein Weg, der längs in einem Bach verläuft, ergibt ein längeres Steinfeld.
