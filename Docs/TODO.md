# TODO – Survivorgame

## Legendäre Waffen (Waffenbruchstücke)

Grundidee: Jede legendäre Waffe besteht aus **3 Bruchstücken**. Erst wenn ein Spieler alle drei
gefunden hat, kann er sie an einer **Legendären Schmiede** neu schmieden. Gelingt das, ist die Waffe
**dauerhaft für einen Charakter freigeschaltet** und kann bei der Charakterauswahl ausgerüstet werden.
Code: `Scripts/Legendary/` (Katalog, LegendaryManager, FragmentDrop, Rucksack-HUD).

- [x] **Entwurf der 5 Waffen und 15 Bruchstücke** mit Icons → `Docs/Legendaere_Waffen.md`
- [x] **Datenmodell**: `LegendaryCatalog` (Waffen, Bruchstücke, Legendäre Gegner); SaveSystem speichert
  geschmiedete Waffen, die zuletzt ausgerüstete Waffe je Charakter und die Dorftruhe je Welt
- [x] **Fundorte**: Gräber befreiter Helden (Griff-Bruchstück), Legendäre Gegner, Gewitterschwinge,
  Champions, Schatz-Caches; nur fehlende Bruchstücke; Lichtsäule beim Fallen, Einblendung „Bruchstück 2/3“
- [x] **Dorftruhen**: Truhe in jedem Dorf, ein gemeinsamer Speicher pro Welt, Ablegen wird sofort gespeichert;
  Rucksack geht am Rundenende verloren (Hinweis nach dem Bosssieg)
- [x] **Neu schmieden** an der Legendären Schmiede (Aktiv-Taste an der Esse): Fortschritt je Waffe,
  ab 3/3 im Rucksack für 500 Gold, Lichtsäule und Druckwellen in der Waffenfarbe
- [x] **Charakterauswahl**: bereit + ▲▼ wechselt die Waffe (nur geschmiedete), wird gemerkt und beim Fortsetzen übernommen
- [x] **Wirkung**: Starterattacke als Variante (Sonnenfunke, Grollschlag, Gezeitenstoß, Sturmsalve, Seelenschnitt),
  zwei Boni je Waffe über die Skilltree-Schlüssel (`w:*`, `t:*`, `g:*`)
- [ ] Im Spiel testen und balancieren: Dropchancen (Ziel 1 Bruchstück alle 2–3 Runden), Schmiedekosten,
  Stärke der Varianten (v. a. Seelenschnitt im Nahkampf, Grollschlag-Betäubung)
- [x] Dorfschmied: Hinweis auf die Legendären Schmieden (wenn Bruchstücke im Rucksack sind)
- [ ] Eigene Grafik für Fels/Glutlache/Sensenhieb der Varianten (derzeit Zonen und Projektile der Starter)
- [ ] **Später**: weitere legendäre Waffen pro Charakter

## Legendäre Gegner

- [x] Feste Horte (deterministisch aus dem Seed, eine 150-Tile-Zelle hat höchstens einen, im Biom ihres Gegners)
- [x] Entdecken ab ~900 px („Legendärer Gegner gesichtet“), danach dauerhaft auf Minikarte und Kartenbildschirm
- [x] 10 Gegner (vorläufig: vergrößerte, eingefärbte Synergie-Gegner mit LP ×30, Schaden ×2,2) plus Gefolge aus dem Biom
- [x] Besiegt-Status im WorldAtlas, zählt nur bei geschaffter Runde; **Rückkehr nach 4 geschafften Runden**
- [x] Status auf dem Kartenbildschirm: „lauert hier“ / „besiegt · kehrt in N Runden zurück“
- [x] Belohnung: 20 % Leib-Bruchstück, sonst 5 % beliebiges fehlendes; 3 Erinnerungen; sicherer magischer Gegenstand
- [ ] Eigene Sprites und Angriffe je Legendärem Gegner (Phasen, Spezialattacke)
- [ ] Im Spiel testen: Dichte der Horte, Stärke gegenüber der Rundenzeit
- [ ] **Später: Questlines** – Bruchstücke und Legendäre Gegner in Questketten einbinden
  (z. B. Wirt gibt Hinweise auf einen Legendären Gegner, Schmiede erzählt die Geschichte der Waffe)

## Aggro und Gegnerwellen

- [x] Gegner streifen in ihrem Revier umher und ziehen Aggro, wenn ein Spieler näher als ~300 px kommt
  (Champions etwas weiter) oder sie trifft; Gefährten im Umkreis ziehen mit, ein rotes „!“ zeigt es an
- [x] Leine: Ist der Spieler über ~950 px weg (3 s) oder im Dorf, geben sie auf und suchen sich dort ein neues Revier
- [x] Gegnerwellen rennen direkt auf die Spieler zu: erste nach 1 min, dann alle 70 → 35 s, ab Minute 15 aus zwei Richtungen;
  Einkesselung, Grabwächter und Gegner im Bosskampf jagen ebenfalls immer (Testtaste F9: Welle sofort)
- [x] Umherstreifende Gegner sind begrenzt (70 + 3 je Schwierigkeitsstufe, höchstens 200)
- [x] Rusk: neue Fähigkeit **Herausforderung** (Spott im Umkreis, +15 % Schadensreduktion während des Spotts);
  Meisterschaft „Ruf des Berges“ zieht die Aggro aller gespawnten Gegner der Karte außer Champions, Bossen, Legendären Gegnern und Jagdzielen
- [ ] Im Spiel testen und balancieren: Aggro-Reichweite, Wellengröße und -takt, Dichte der Streuner
- [ ] Weitere Aggro-Fähigkeiten (z. B. Thalira-Köder, Morvaine-Diener als Ziel)

## Koop-Pause und Einstellungen

- [x] Händler, Dorf, Inventar: Zeit steht nur, wenn **alle** Spieler in Menüs sind; Pausenmenü und Zwischensequenzen halten weiter alles an
- [x] Level-Up hält die Zeit für alle an, bis jeder gewählt hat (Wunsch des Users: so war es besser)
- [x] Händler, Dorfgebäude und Inventar öffnen sich nur für den Spieler, der sie aufruft
- [x] Wer noch im Menü ist, folgt dem nächsten freien Mitspieler in normaler Laufgeschwindigkeit (Eingaben steuern dann nur das Menü)
- [x] Abdunklung hinter den Menüs nur, solange die Zeit steht
- [x] Einstellungen → Audio: Stummschalten
- [x] Laden, Schmied, Verzauberer und andere Dorfgebäude: Y / Tab / Num 2 wechselt ins Inventar und zurück (auch B / „Zurück“ führt zurück); Schmied-Reiter bleibt, LB/RB wechselt die Reiter; Händler-Vergleich jetzt auf X / F / Num 3
- [x] Läuft die Zeit (ein Mitspieler ist fertig), werden offene Menüfenster durchsichtig (40 %)
- [x] Im Dorf folgt niemand: Wer im Menü ist, bleibt vor seinem Gebäude stehen (jeder kauft unabhängig ein)
- [ ] Im Spiel testen: Koop mit mehreren Gamepads (Level-Up gemeinsam, Folgen, Schaden im Menü)

## Balance

- [x] Morvaine Seelensturm abgeschwächt: Wachstum nur bis zum 9. Sturm, Radius 220 + 12 je Sturm (Willenskraft gedämpft, max. 420 px), Schaden 35 + 8 je Sturm; Schwelle +15 je Sturm (max. 110), Seelen-Chance 25 %
- [x] Seelensturm nicht mehr automatisch: voller Vorrat bleibt, Auslösen mit der Spezial-Taste; Seelen kreisen sichtbar um Morvaine, bei vollem Vorrat enger/heller + pulsierender Ring, Funken, Hinweis „Seelensturm bereit [Taste]“
- [ ] Im Spiel prüfen, ob der Seelensturm spät noch zu stark oder jetzt zu schwach ist

## Ausweichen

- [x] Ausweich-Move je Charakter: B (Gamepad), linke Strg (WASD), rechte Strg (Pfeiltasten; „Alles aufheben“ dort nur noch Num 0)
  - Esmeralda Flammensprung (7 s, Brand am Absprung) · Rusk Steinhaut (10 s, reglos + unverwundbar, Stoßwelle)
  - Thalira Wellengleiten (7 s, nass + langsamer) · Vehyr Windschritt (4 s, weit) · Morvaine Schattenschritt (8 s, unverwundbar + schneller)
- [x] Ausdauer verkürzt die Ausweich-Abklingzeit (3 % je Punkt, höchstens halbiert); Ausweichchance jetzt über Beweglichkeit (0,3 % je Punkt, max. 20 %)
- [ ] Im Spiel testen: Abklingzeiten, Distanzen, Lesbarkeit des Abklingbogens; eigene Sounds (Docs/Sounds.md „Ausweichen“)
- [ ] Später: Skilltree-Knoten / Gegenstände, die den Ausweich-Move verändern

## Steuerung

- [x] Einstellungen → Steuerung: Belegung je Schema (Tastatur 1 WASD, Tastatur 2 Pfeile, Gamepad) für Bewegen (Tastatur), Aktiv, Ausweichen, Alles aufheben, Inventar, Spezial; Tausch bei doppelter Belegung, „Standard“; sofort gespeichert (settings.cfg [bindings], Core/InputBindings.cs)
- [x] Neue Spezial-Taste: RB / E / Umschalt rechts
- [x] Tastendrücke für Ausweichen/Spezial im Bild-Takt abgefragt (im Physik-Takt gingen bei hoher Bildrate Drücke verloren)
- [ ] Menütasten (Bestätigen, Zurück, Tab/Y, Info) sind noch fest
- [ ] Im Spiel testen: Umbelegen mit echtem Gamepad (Trigger LT/RT), zwei Tastatur-Spieler mit überschneidenden Tasten

## Karte & Erkundung (in Arbeit)

- [x] Aufgedeckte Gebiete bleiben pro Seed über Runden hinweg erhalten – nur wenn die Runde geschafft wird
- [x] Kartenbildschirm nach der Charakterauswahl (Zoom, Spawnpunkt wählen)
- [x] Gefundene Dörfer als Spawnpunkt wählbar
- [x] Dorfnamen per Zufallsgenerator, Einblendung beim Entdecken
- [x] Legendäre Schmieden an besonderen Orten mit dramatischen Namen
- [ ] Im Spiel testen: Kartenbildschirm mit mehreren Gamepads, Spawn im Dorf
- [x] Caches (Versteck / Vorrat / Schatz) unter Steinen und an Bäumen, Beute: Gold, Materialien, Gegenstände
- [x] Wachtürme, Aussichtspunkte und Leuchttürme decken die Karte im Umkreis auf
- [x] Caches: kleine Chance auf Bruchstücke legendärer Waffen (Schatz, 1,5 %)
- [ ] Türme auf dem Kartenbildschirm (Spawnauswahl) anzeigen und im WorldAtlas merken
- [ ] Im Spiel testen: Cache-Dichte, Turm-Reichweite, Aufdeck-Ruckler bei großen Radien

## Milestone: Welt im Stilprobe-Stil

Probe lief zuerst für **Wiese und Wald**, inzwischen für alle Biome (Option „Neue Weltgrafik (Probe)“): Boden-Shader aus der Biomkarte,
einzelne Baum-/Busch-/Felssprites aus `Tools/WorldArt`, Schlagschatten in die nächstdunklere Palettenfarbe.

- [ ] Probe Wiese/Wald im Spiel prüfen (Lesbarkeit, Dichte, Performance mit 4 Spielern)
- [x] **Restliche Biome im neuen Stil** – alle 22 Biome im Boden-Shader, Objekte je Biom (`BiomeObjects` in WorldArtLayer),
      neue Generatoren in `Tools/WorldArt/BiomeGen.cs` (Export über `Export-WorldSprites.ps1`, Gruppe = `set` in objects.json)
  - [x] Wasser mit Ufern (Sandsaum, nasser Sand, Schaumkante, flache Zone, wandernde Lichtstreifen)
  - [x] Sumpf (Schlamm, Moorwasser mit Seerosen und Blasen, Moosbäume, tote Bäume, Schilf) · Nasswiese mit Pfützen
  - [x] Gebirge: Fels mit Rissen und Geröll, große Felsbrocken, vereinzelte Nadelbäume
  - [ ] Gebirge als echte 3/4-Klippen (Kanten, begehbare Hänge) – steht noch aus
  - [x] Eis: Schnee mit Glitzern, Eisfläche mit Rissen, Gletscherspalten, Eisblöcke, Kristalle, verschneite Nadelbäume/Büsche
  - [x] Vulkan (Basalt, fließende Lavaadern, Funken, Glutriss-Basalt, verkohlte Bäume) · Asche, Vernarbte Hänge
  - [x] Wüste (Dünen, Windrippel, Kakteen, Sandstein) / Halbwüste (Dornbüsche) · Hochweide, Kältesteppe (Nadelbäume)
  - [x] Drachenfriedhof (gebleichter Boden, Knochensplitter, Rippenbögen, Stoßzähne)
  - [x] Insel (Palmen, Sandflecken)
  - [x] Heldengrab (überwachsene Steinplatten mit glimmenden Runen, Steinmale mit Türkis-Glimmmoos)
  - [ ] Im Spiel prüfen: Dichte je Biom, Lesbarkeit von Lava/Wasser, Performance des größeren Shaders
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
- [x] Schmied: Reiter stehen fest über der Liste (scrollen nicht mit), LB/RB wechselt; neuer Reiter **Verwerten** (Rucksack-Teile → Material: Normal 1, Magisch 2, Selten 3, Legendär 5, Set 1 veredeltes; + halbe Aufwertungs-Materialien)
- [x] Materialhändler: je Material − (verkaufen) · Bestand · + (kaufen)
- [x] Deutlich weniger Material: Gegner 0,8 % (vorher 4 %), Champion 1, Boss 6; Caches 0–1 / 1–2 / 2–3
- [x] Bruchstück-Anzeige (Truhe, Rucksack-HUD): Teil + echter Stand „n/3 gesammelt“ statt der Teilnummer; Rucksack und Truhe getrennt („1/3 im Rucksack (+1 in der Truhe)“), auch im Fund-Banner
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
