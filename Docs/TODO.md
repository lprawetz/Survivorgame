# TODO – Survivorgame

## Legendäre Waffen (Waffenbruchstücke)

Grundidee: Jede legendäre Waffe besteht aus **3 Bruchstücken**. Erst wenn ein Spieler alle drei
gefunden hat, kann er sie an einer **Legendären Schmiede** neu schmieden. Gelingt das, ist die Waffe
**dauerhaft für einen Charakter freigeschaltet** und kann bei der Charakterauswahl ausgerüstet werden.

- [x] **Entwurf der 5 Waffen und 15 Bruchstücke** mit Icons → `Docs/Legendaere_Waffen.md`
- [ ] **Datenmodell**
  - [ ] `LegendaryWeaponCatalog`: Id, Name, Charakter, Beschreibung, 3 Bruchstück-Ids, Icon
  - [ ] Bruchstücke im SaveSystem pro Welt/Spielstand speichern (gefundene Ids), nicht nur pro Runde
  - [ ] Freigeschaltete Waffen pro Charakter im SaveSystem (`legendaryWeapons`)
  - [ ] Ausgerüstete Waffe pro Charakter merken (letzte Wahl vorbelegen)
- [ ] **Fundorte der Bruchstücke**
  - [ ] Gräber von bereits befreiten Helden geben statt des Helden ein Bruchstück
  - [ ] Optional: Legendäre Gegner (siehe unten) lassen Bruchstücke fallen
  - [ ] Bruchstücke nicht doppelt vergeben, solange noch fehlende existieren
  - [ ] Fund-Effekt + Meldung („Bruchstück 2/3: …“)
- [ ] **Dorftruhen (gemeinsamer Speicher)**
  - [ ] Bruchstücke gehen beim Rundenende verloren, außer man legt sie in einer Dorftruhe ab
  - [ ] Alle Truhen bilden zusammen **einen** Speicher – von jedem Dorf aus erreichbar
  - [ ] Speicher pro Welt im WorldAtlas (Ablegen zählt sofort, auch wenn man danach stirbt)
  - [ ] Truhe als Gebäude/Objekt im Dorf, eigene kleine UI (Rucksack-Bruchstücke ↔ Truhe)
  - [ ] Wer zur Legendären Schmiede reist, nimmt die Bruchstücke vorher aus der Truhe mit
- [ ] **Dropchancen niedrig halten** – Richtwert: ein Bruchstück alle 2–3 Runden;
  eine Waffe (3 Bruchstücke) also etwa nach 6–10 Runden, nicht schneller
- [ ] **Neu schmieden**
  - [ ] Nur an einer Legendären Schmiede möglich (normaler Dorfschmied: Hinweistext)
  - [ ] Schmiede-UI: zeigt Waffen mit Fortschritt (0–3 Bruchstücke), Schmieden ab 3/3
  - [ ] Kosten (Gold + Materialien?) – Balance offen
  - [ ] Dramatischer Schmiede-Effekt beim Erfolg
- [ ] **Charakterauswahl**
  - [ ] Waffen-Slot pro Spieler, Wechsel per Taste (nur freigeschaltete Waffen dieses Charakters)
  - [ ] Auswahl in `PlayerSelection` übernehmen und in GameWorld anwenden
- [ ] **Wirkung**
  - [ ] Verändert die Starterattacke (eigene Variante pro Waffe)
  - [ ] Zusätzliche Boosts für einen Playstyle (z. B. Brand-Build, Tank, Kritisch)
  - [ ] Pro Charakter erst eine Waffe, Struktur offen für weitere
- [ ] **Später**: weitere legendäre Waffen pro Charakter

## Legendäre Gegner

- [ ] Feste Orte auf der Karte (deterministisch aus dem Seed, wie die Legendären Schmieden)
- [ ] Erst sichtbar, wenn das Gebiet aufgedeckt ist; danach dauerhaft auf der Karte
- [ ] Besiegt-Status pro Welt speichern (zählt nur, wenn die Runde geschafft wird – wie die Karte)
- [ ] **Respawn nach einigen Runden** (z. B. 3–5 geschaffte Runden; Zähler pro Gegner im WorldAtlas)
- [ ] **Status auf dem Kartenbildschirm** (Spawnauswahl): lebendig / besiegt + „kehrt in N Runden zurück“
- [ ] **Belohnung: Dropchance für Bruchstücke**
  - [ ] Jeder Legendäre Gegner hat 1–2 „Leib-Bruchstücke“ mit deutlich besserer Chance
  - [ ] Grundsätzlich kann jedes noch fehlende Bruchstück fallen (kleine Chance)
  - [ ] Dazu Erinnerungen / besondere Items
- [ ] **Später: Questlines** – Bruchstücke und Legendäre Gegner in Questketten einbinden
  (z. B. Wirt gibt Hinweise auf einen Legendären Gegner, Schmiede erzählt die Geschichte der Waffe)

## Karte & Erkundung (in Arbeit)

- [x] Aufgedeckte Gebiete bleiben pro Seed über Runden hinweg erhalten – nur wenn die Runde geschafft wird
- [x] Kartenbildschirm nach der Charakterauswahl (Zoom, Spawnpunkt wählen)
- [x] Gefundene Dörfer als Spawnpunkt wählbar
- [x] Dorfnamen per Zufallsgenerator, Einblendung beim Entdecken
- [x] Legendäre Schmieden an besonderen Orten mit dramatischen Namen
- [ ] Im Spiel testen: Kartenbildschirm mit mehreren Gamepads, Spawn im Dorf
- [x] Caches (Versteck / Vorrat / Schatz) unter Steinen und an Bäumen, Beute: Gold, Materialien, Gegenstände
- [x] Wachtürme, Aussichtspunkte und Leuchttürme decken die Karte im Umkreis auf
- [ ] Caches: kleine Chance auf Bruchstücke legendärer Waffen (sobald Bruchstücke im Code sind)
- [ ] Türme auf dem Kartenbildschirm (Spawnauswahl) anzeigen und im WorldAtlas merken
- [ ] Im Spiel testen: Cache-Dichte, Turm-Reichweite, Aufdeck-Ruckler bei großen Radien

## Milestone: Welt im Stilprobe-Stil

Probe läuft bereits für **Wiese und Wald** (Option „Neue Weltgrafik (Probe)“): Boden-Shader aus der Biomkarte,
einzelne Baum-/Busch-/Felssprites aus `Tools/WorldArt`, Schlagschatten in die nächstdunklere Palettenfarbe.

- [ ] Probe Wiese/Wald im Spiel prüfen (Lesbarkeit, Dichte, Performance mit 4 Spielern)
- [ ] **Restliche Biome im neuen Stil**
  - [ ] Wasser mit Ufern (Uferkante, Schaum, flache Zonen)
  - [ ] Sumpf
  - [ ] Gebirge als 3/4-Klippen (Kanten, begehbare Hänge)
  - [ ] Eis
  - [ ] Vulkan
  - [ ] Wüste / Halbwüste
  - [ ] Drachenfriedhof
  - [ ] Insel
  - [ ] Heldengrab
- [ ] **Passende Grafik für Orte**: Dörfer, Legendäre Schmieden, Gräber
- [ ] **Maßstab & Lesbarkeit**: Umrisse der Figuren, gedämpfter Boden um Figuren/Gegner, Geschosse gut sichtbar
- [ ] Danach: alte Kachelgrafik entfernen, neue Welt als Standard

## Gegner-Synergien

Vorschau: `Docs/Gegner/Gegner_Vorschau.png` · Code: `Scripts/Combat/Enemies/` · Sprites: `Tools/EnemyArt/Export-Enemies.ps1`

- [x] Moosmutter (Heilerin, ab 5 min), Stachelspucker (Fernkampf, ab 7), Borkenwächter (Schild, ab 10),
      Pfahlträger + Blutpfahl (Antreiben, ab 13), Knochenrufer + Knochenknecht (Erwecken, ab 16)
- [x] Trupps: Unterstützer + Eskorte, 55 s → 25 s, ab Minute 20 auch zwei Unterstützer zusammen
- [x] Einzelne Unterstützer zwischen normalen Gegnern, Obergrenze wächst mit der Schwierigkeit
- [x] Testtaste F8 (nur aus dem Editor): Trupp mit dem nächsten Unterstützer-Typ
- [ ] Im Spiel testen: Balance (Heilmenge, Schildstärke, Antreiben), Lesbarkeit der Wellen und Ringe
- [ ] Endgültige Sprites (z. B. Retro Diffusion, dann `Convert-Sprite.ps1`) + Lauf-/Angriffsanimationen
- [ ] Biom-Varianten der Unterstützer (z. B. Frost-Moosmutter, Wüsten-Spucker als Standard nur in der Wüste)
- [ ] Weitere Ideen: Rudelführer (Gegner folgen ihm, fliehen bei seinem Tod), Seelenband (Schaden teilen),
      Sprengkäfer, die neben Totems explodieren

## Gegenstände und Schmied

- [x] Normale Rüstung (Kopf, Brust, Hände, Füße) beim Händler, im Glücksspiel und als Fund; Icons: Tools/gen_item_icons_armor.js
- [x] Set-Teile nicht mehr beim Händler: Schmied fertigt sie aus veredeltem Material (Brust 4, sonst 3 + Gold)
- [x] Seltener Set-Drop: Boss 8 %, Jagdziel 2 %, Champion 0,3 % (EnemySpawner, Export-Werte)
- [ ] Im Spiel testen und Kosten/Dropchancen balancieren

## Skilltree

- [ ] **Unterschiedliche Layouts pro Charakter** (eigene Netzform, Äste und Keystones je Element)
- [ ] **Tier-2-Materialien für große Knoten**: Notables/Keystones brauchen zum Freischalten zusätzlich
  spezielle Tier-2-Materialien, die man beim Schmied aus niedrigleveligen Materialien herstellt
  - [x] Rezepte beim Schmied: 5× Grundmaterial + 40 Gold → 1× veredelt (Reiter „Veredeln“, ItemCatalog/MaterialCatalog)
  - [ ] Skilltree-Knoten mit Kosten in veredeltem Material verknüpfen
  - [ ] Anzeige der Materialkosten im Skilltree-Infofenster

## Fähigkeiten als Elementarbending

Entschieden: Alle Charaktere kämpfen mit Elementarbending, die Elemente nehmen feste Formen an (Luftpfeil, Feuerball …).
Morvaines Element sind Seelen. Formen-Vokabular und Durchsicht aller Fähigkeiten: `Docs/Elementarbending.md`.

- [x] **Entscheiden**, ob alle fünf Charaktere so konzipiert werden → ja
- [x] Formen-Vokabular je Element
- [x] Bestehende Fähigkeiten durchgegangen
- [x] **Grund-Animation für alle Fähigkeiten**: Element sammelt sich, nimmt Form an, zieht eine Spur, löst sich auf (`ElementFx`)
- [ ] Offene Punkte aus der Durchsicht entscheiden: Scherenschnitt (Papier → Wind?), Knochenspeer, Blutpakt (→ Seelenpakt?)
- [ ] Darstellungen anpassen: Steinwurf (Stein bricht aus dem Boden), Ruf der Tiefe (Boden trägt Gegner heran),
      Spiegelbild (Gestalt aus Wasser), Grabeskälte (Kreis aus Seelen), Seelenernte (Seele fährt in Knochen), Totenglocke (Glocke aus Seelenlicht)
- [ ] Im Spiel prüfen: Lesbarkeit und Leistung der Partikel mit 4 Spielern und vielen Geschossen
