# TODO – Survivorgame

Nur offene Entwicklungspunkte. Keine Test Todos. Erledigtes wird gelöscht – was wann gemacht wurde, steht in der Git-Historie.

## Eingang

Hier einfach formlos reinschreiben, was auffällt – ohne Sortierung, gern in Stichworten.
Claude sortiert die Punkte bei der nächsten Arbeit in die Abschnitte unten ein (und fragt bei Unklarem nach).

-Die Charakterdetailansicht wirkt etwas überladen. Vor allem mit mehreren Spielern, wird es schnell unübersichtlich.
-Gräber sollen einen festen Spawnpunkt haben und es soll entsprechend pro Runde nicht nur eins geben. Der Leuchteffekt am Bildschirmrand soll auftauchen, wenn man sich in der Nähe eines Grabes befindet, in dem in sich ein Toter Held befindet. Wenn ich es richtig verstehe ist es derzeit so, dass zum festen Zeitpunkt in einer festgelegten Entfernung vom Spieler das Grab spawnt. Die Entfernung soll verwendet werden als entfernung für den Leuchteffekt. Wird sie unterschritten beginnt der Effekt. Er verhält sich genau wie jetzt auch.
-Für die Gräber brauchen wir bessere, vielseitigere und komplexere Challenges. (Das sollten wir zuerst diskutieren)

## Legendäre Waffen (Waffenbruchstücke)

Code: `Scripts/Legendary/` · Entwurf: `Docs/Legendaere_Waffen.md`

- [ ] Eigene Grafik für Fels/Glutlache/Sensenhieb der Varianten (derzeit Zonen und Projektile der Starter)
- [ ] **Später**: weitere legendäre Waffen pro Charakter

## Legendäre Gegner

- [ ] Eigene Sprites und Angriffe je Legendärem Gegner (Phasen, Spezialattacke)
- [ ] **Später: Questlines** – Bruchstücke und Legendäre Gegner in Questketten einbinden
  (z. B. Wirt gibt Hinweise auf einen Legendären Gegner, Schmiede erzählt die Geschichte der Waffe)

## Aggro und Gegnerwellen

- [ ] Weitere Aggro-Fähigkeiten (z. B. Thalira-Köder, Morvaine-Diener als Ziel)

## Ausweichen

- [ ] Eigene Sounds (Docs/Sounds.md „Ausweichen“)
- [ ] Später: Skilltree-Knoten / Gegenstände, die den Ausweich-Move verändern

## Steuerung

- [ ] Menütasten (Bestätigen, Zurück, Tab/Y, Info) sind noch fest

## Karte & Erkundung

- [ ] Türme auf dem Kartenbildschirm (Spawnauswahl) anzeigen und im WorldAtlas merken

## Milestone: Welt im Stilprobe-Stil

Neue Weltgrafik (Option „Neue Weltgrafik (Probe)“): Boden-Shader aus der Biomkarte, Sprites aus `Tools/WorldArt`.

- [ ] Gebirge als echte 3/4-Klippen (Kanten, begehbare Hänge)
- [ ] **Passende Grafik für Orte**: Legendäre Schmieden, Gräber
- [ ] Wasser selbst blockiert den Spieler noch nicht
- [ ] **Maßstab & Lesbarkeit**: Umrisse der Figuren, gedämpfter Boden um Figuren/Gegner, Geschosse gut sichtbar
- [ ] Danach: alte Kachelgrafik entfernen, neue Welt als Standard

## Gegner-Synergien

Vorschau: `Docs/Gegner/Gegner_Vorschau.png` · Code: `Scripts/Combat/Enemies/` · Sprites: `Tools/EnemyArt/Export-Enemies.ps1`

- [ ] Endgültige Sprites (z. B. Retro Diffusion, dann `Convert-Sprite.ps1`) + Lauf-/Angriffsanimationen
- [ ] Biom-Varianten der Unterstützer (z. B. Frost-Moosmutter, Wüsten-Spucker als Standard nur in der Wüste)
- [ ] Weitere Ideen: Rudelführer (Gegner folgen ihm, fliehen bei seinem Tod), Seelenband (Schaden teilen),
      Sprengkäfer, die neben Totems explodieren

## Skilltree

- [ ] **Unterschiedliche Layouts pro Charakter** (eigene Netzform, Äste und Keystones je Element)
- [ ] Eigene Grafik für den Schrein und ein Essenz-Symbol an Kernpunkten im Baum

## Fähigkeiten als Elementarbending

Alle Charaktere kämpfen mit Elementarbending (feste Formen je Element, Morvaine: Seelen). Details: `Docs/Elementarbending.md`.

- [ ] Offene Punkte aus der Durchsicht entscheiden: Scherenschnitt (Papier → Wind?), Knochenspeer, Blutpakt (→ Seelenpakt?)
- [ ] Darstellungen anpassen: Steinwurf (Stein bricht aus dem Boden), Ruf der Tiefe (Boden trägt Gegner heran),
      Spiegelbild (Gestalt aus Wasser), Grabeskälte (Kreis aus Seelen), Seelenernte (Seele fährt in Knochen), Totenglocke (Glocke aus Seelenlicht)
