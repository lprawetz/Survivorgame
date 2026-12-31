# Übergabe: Stand vom 31.12.2026

Zum Weiterarbeiten auf einem anderen Rechner. Offene Aufgaben stehen in [TODO.md](TODO.md), Regeln für das Gelände in
[Generierungsregeln.md](Generierungsregeln.md), die Technik in [Gelaende.md](Gelaende.md).
Für Claude auf dem neuen Rechner: „Lies `Docs/Uebergabe.md`“.

## Einrichten

1. Branch `feature/gelaende-dorfwege` holen (nach dem Zusammenführen des Pull Requests: `main`).
2. Nötig sind **Godot 4.8 (.NET/Mono)** und das **.NET 10 SDK**.
3. `dotnet build` ausführen, danach das Projekt einmal im Editor öffnen (importiert Bilder und Töne; `.godot/` ist nicht im Repo).

**Spielstände sind nicht im Repo.** Sie liegen unter `%APPDATA%\Godot\app_userdata\Survivorgame`. Wer sie mitnehmen will,
kopiert bei geschlossenem Spiel `game_save.json`, `worlds.cfg`, `settings.cfg` und, falls vorhanden, `session.json` (laufende
Runde) und `world_*` (aufgedeckte Karte je Welt). Ohne `worlds.cfg` verliert eine Welt ihren Namen und die Angabe, nach
welchen Regeln sie entstanden ist.

## Was dieser Branch bringt

- **Neue Weltgenerierung** für alle neu angelegten Welten („Generation 4“): Flussgebiete mit berechnetem Wasser, Biome nach
  Höhe, große Gebirgszüge, Lava, Brücken, Steinbrücken, Trittsteine und Furten. Dörfer liegen mindestens 80 Kacheln
  auseinander, Schmieden in großen Gebirgszügen, Grabinseln vor Seedörfern.
- **Gelände im Spiel:** begehbare Berge, Dorfwege, Hügel und Dünen, Nebel in der Tiefe, Kamerazoom mit der Höhe.
- **Bäche** sind schmal und geschwungen, Wege führen als steinige Furt hindurch.
- **Weltverwaltung:** Welten benennen, umbenennen, löschen.
- **Gezeitenmutter** haust an See- und Meeresufern. Kein Hort liegt mehr am Dorf oder auf einer kleinen Insel (neue Welten).
- **Entfernt:** alte Kachelgrafik mit ihrer Option und die Geländeprobe (`MountainProbe`). `MapGenerator` ist jetzt ein
  einfacher `Node2D` und berechnet nur noch Biome; gezeichnet wird alles von `WorldArtLayer`.
- **Fliegende Gegner:** Hauptursache behoben, das Protokoll läuft noch mit (siehe TODO).

## Wichtig beim Weiterbauen

- **Begonnene Welten nicht verschieben.** Jede Welt merkt sich ihre Generation (`WorldList`, `MapGenerator.Generation`). Wer
  die Lage von Gelände, Orten oder Wegen ändert, braucht dafür eigentlich eine neue Generation. Aussehen und Verhalten sind frei
  änderbar. `map.Basins != null` bedeutet Generation 4 oder neuer. Die Generationen 1–3 sind Entstehungsregeln alter Welten
  und müssen bleiben.
  Ausnahme bisher: Die neue Hortregel gilt auch in schon begonnenen Welten der Generation 4. Dort können Horte umgezogen sein
  und alte Kartenmarkierungen stehen bleiben.
- **Geländeentschlüsse** immer gleich in `Generierungsregeln.md` eintragen, auch wenn sie erst geplant sind.
- **Todos:** Neues formlos in den „Eingang“ der TODO.md, Erledigtes löschen.
- **Entschieden:** Die Entfernung der großen Gebirge vom Start bleibt vorerst so. Der Drachenfriedhof kommt später, seine
  Spielmechanik ist offen.

## Prüfen

Ein Rundenstart verändert den Spielstand. Testläufe deshalb immer mit eigenem `APPDATA`; die Skripte erledigen das (Git Bash):

```
export GODOT="/c/Pfad/zu/Godot_v4.8-stable_mono_win64_console.exe"
Tools/Pruefen/karte.sh 7 21 99                          # Kartenprobe ohne Fenster
Tools/Pruefen/welt.sh a 4 7 --places --only=Uferhort    # Dörfer, Gräber, Horte
Tools/Pruefen/welt.sh b 4 7 --shots                     # Bilder der Messorte
```

Alle Optionen stehen in [Gelaende.md](Gelaende.md), Abschnitt „Prüfen“. Nützliche Seeds: 7, 99 und 1882412622 (Generation 4),
21 (Generation 3).

## Noch nicht getestet

- Koop mit mehreren Spielenden im neuen Gelände
- Trittsteine mit echter Steuerung und eine ganze Fährfahrt
- Weltverwaltung mit Maus und mit echtem Gamepad (nur simulierte Eingaben)
- zugefrorene Bäche (nicht im Bild geprüft)

## Bekannt

- Etwa 7 % der Gegner kommen an Lavarändern nicht an (TODO „Gegner an Uferecken“).
- Ein Weg, der längs in einem Bach verläuft, ergibt ein längeres Steinfeld.
- In alten Welten kann ein Hort nah an einem Dorf liegen, und im Eis kann eine grüne Palmeninsel vorkommen.
- `Forge_Hearth`, `Forge_Pillar` und `Forge_Anvil` (`Assets/World/Places`) nutzt seit dem Löschen der Geländeprobe nichts mehr.
