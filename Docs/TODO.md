# TODO – Survivorgame

Nur offene Entwicklungspunkte. Keine Test Todos. Erledigtes wird gelöscht – was wann gemacht wurde, steht in der Git-Historie.

## Eingang

Hier einfach formlos reinschreiben, was auffällt – ohne Sortierung, gern in Stichworten.
Claude sortiert die Punkte bei der nächsten Arbeit in die Abschnitte unten ein (und fragt bei Unklarem nach).

## Bugs

- [ ] **Backspace beim Umbenennen einer Welt** funktioniert nicht (Code: `Scripts/UI/Menus/WorldDialog.cs`, `_Input`
      fängt die Taste vermutlich vor dem Textfeld ab)
- [ ] **Brücken ohne Kollision**: Man kann seitlich von der Brücke herunter bzw. durch ihre Brüstung laufen
      (Code: `Scripts/World/Crossing.cs`, `RoadMap.Bridge`)
- [ ] **Quest verschwindet nach dem Laden**: Quest im Wirtshaus angenommen, Gegner auf der Karte gefunden, gespeichert und
      verlassen. Nach dem Fortsetzen war der Gegner weg. Quest und Gegner müssen erhalten bleiben (`GameWorld.CaptureSession`/`ApplySession`)
- [ ] **Upgrade „Fläche“ soll auch Projektile größer machen**
- [ ] **Fliegende Gegner: Protokoll wieder entfernen**, wenn beim Spielen keine mehr auftauchen
      (`Scripts/Combat/EnemyMotionLog.cs`, Aufruf in `GameWorld._Ready`, `EnemyBase.DescribePush`; schreibt nach
      `user://enemy_motion.log`). Behobene Ursache: genau aufeinander stehende Gegner (`EnemyBase.SeparateFromTwin`).
      Am 31.12.2026 wieder 16 Einträge, 15 davon außerhalb des Bildes. Verdacht: Wellen entstehen im Wasser und werden ans
      Ufer geschoben
- [ ] **Kurze Ruckler von etwa 0,1 s**, wenn ein Dorf, ein Heldengrab oder eine Fähre in der Ferne entsteht. Der große (0,4 s,
      Friedhofsboden) ist behoben.
      Messen: `--terrain-check --seed=21 --ride=30` (`Docs/Gelaende.md`), nennt, was im jeweiligen Bild entstanden ist
- [ ] **Verwerten beim Schmied: Liste rutscht weg**: Bei vielen Gegenständen wandert die Scrollleiste mit jedem Verwerten
      weiter nach unten, bis der nächste Gegenstand oben aus dem Bild ist. Der markierte Eintrag muss sichtbar bleiben
      (Code: `Scripts/UI/VillageUI.cs`, `Refresh`/`RestoreScroll`)
- [ ] **Neu würfeln beim Levelup**: Die Markierung soll auf „Neu würfeln“ bleiben, statt auf die erste Karte zu springen
      (Code: `Scripts/UI/LevelUpUI.cs`, Ende von `OnOptionsReady`)

## Ausrüstung und Dorf-Menüs

Code: `Scripts/Equipment/` · `Scripts/UI/VillageUI.cs` · `Scripts/World/Village/VillageServices.cs`

- [ ] **Set-Gegenstände so gut wie seltene**: Anzahl und Höhe der Attribute angleichen. Heute haben Set-Teile feste 1–2
      Attribute mit 3–4 Wertpunkten (`ItemCatalog.AddSet`), seltene 3 Attribute mit 7, Brust 8 (`ItemGenerator.Budget`)
- [ ] **Gesammelt verwerten**: Beim Schmied alle Gegenstände bis zu einem gewählten Seltenheitsgrad auf einmal verwerten.
      Set-Teile und Uniques sind immer ausgenommen, vorher kommt eine Rückfrage
- [ ] **Glücksspieler**: Gewonnene Gegenstände mit Icon und in der Farbe ihrer Seltenheit anzeigen (`BuildGamble`,
      heute nur Text in der Statuszeile)
- [ ] **Attributtexte aktualisieren**: Sie beruhen noch auf alten Versionen (Code: `AttributeExtensions.Effect` in
      `Scripts/Characters/CharacterData.cs`, `InventoryPanel.ShowAttributeInfo`). Bekannt: Das Inventar rechnet
      Levelup-Upgrades in die Werte ein, erklärt sie aber nur mit Punkten (z. B. Geschosse „höchstens +2“).
      **Offen**: welche Texte sind noch aufgefallen?
- [ ] **Preise der Wanderhändler staffeln**: Normale Gegenstände deutlich günstiger, mit der Seltenheit bis zu den heutigen
      Preisen ansteigend (heute Grundpreis normal 120, magisch 200, selten 300, einzigartig 600, dazu −10 … +30 Gold;
      Code: `Scripts/Combat/Merchant.cs`, Angebot erzeugen, `basePrice`)

## Neue Weltgenerierung

Code: `Scripts/World/Generation/` · Regeln: `Docs/Generierungsregeln.md` · Technik: `Docs/Gelaende.md`.

- [ ] **Gegner an Uferecken**: Einzelne Gegner bleiben an Ecken von Ufern und Lavarändern hängen, obwohl das Wegfeld einen Weg kennt
      (Code: `Scripts/Combat/NavField.cs`, Prüfung: `--crossings --fight`)
- [ ] **Kuppen im Flachland wirken unnatürlich**: Eine einzelne Erhebung wird als scharfer Grat mit Treppenkanten und
      flacher grauer Felsfläche gezeichnet (Bild: `Docs/Visuelle Fehler/Geländeerhebung wird unnatürlich gezeichnet.png`;
      Code: `BasinWorld.HillShape`, Fels in `WorldGround.gdshader`)
- [ ] **Keine Brücke an einer Flussmündung**: Brücken entstehen dort, wo ein Bach in den Fluss mündet; sie sollen davor
      oder dahinter queren (Bild: `Docs/Visuelle Fehler/Brücken sollten nicht an einem Flusszulauf entstehen.png`;
      Code: `RoadMap.Leap`, `Span`)
- [ ] **Furten ohne dunkelgraue Unterlage**: Am Wegübergang soll das Wasser sichtbar zwischen den Steinen hindurchfließen
      (Bild: `Docs/Visuelle Fehler/Die dunkelgraue unterlegung beim Wegübergang …png`; Code: Furt im Wegabschnitt von
      `WorldGround.gdshader`, `ford`)
- [ ] **Gebäude und Aussichtstürme in den Maßstab aufnehmen**: Das Verhältnis Gebirge – Bäume – Figuren (Bäume
      `TreeScale`, `Docs/Gelaende_Zielbild.md`) auch für Häuser und Türme festlegen und anpassen.
      **Erst kurz gemeinsam beraten**
- [ ] **Aussichtsturm am Gebirge umgestalten**, damit er erkennbar wie ein Turm aussieht. Heute ist es ein Felskegel mit
      heller Spitze (`Assets/World/Places/Tower_Lookout.png`, erzeugt in `Tools/WorldArt/PlaceGen.cs`, Fall `tower_lookout`;
      Platzierung: `PoiManager`, `TowerKind.Aussichtspunkt`)
- [ ] **`Docs/Gebirge_Technik.md` löschen**, sobald die Weltgenerierung weitgehend fertig ist (Technik der gelöschten
      Geländeprobe, nur noch zum Vergleich; dann auch den Verweis in `Docs/Gelaende.md`, Abschnitt Höhenwirkung, entfernen)

## Teleport zwischen Dörfern

Code: `Scripts/World/Village/VillageManager.cs` · Karte: `Scripts/UI/WorldMapScreen.cs`, `Scripts/UI/Menus/SpawnSelect.cs`

- [ ] **Wegpunkt in jedem Dorf**: antik wirkende Steinplatte mit Verzierungen und Runen. Die Runen leuchten erst, wenn alle
      Spieler:innen auf der Platte stehen
- [ ] **Teleport**: Leuchten die Runen, öffnet die Aktionstaste die Karte wie bei der Auswahl des Spawnpunkts. Zur Wahl stehen
      die Wegpunkte der anderen entdeckten Dörfer
- [ ] **Animation**: Nach der Wahl schließt sich die Karte. Die Charaktere steigen ein wenig in die Luft, leuchten in ihrer Farbe
      und verpuffen in einem farblich passenden Lichtblitz. Das Bild wird dabei hell, als würde man geblendet. Am Ziel
      normalisiert sich die Sicht, die Charaktere stehen auf der Zielplatte
- [ ] **Laden während der Animation**: Der Zielbereich lädt ab der Wahl im Hintergrund. Das Bild bleibt hell, bis er fertig ist

## Großprojekt: Mehr zu tun in der Welt

- [ ] **Später: Drachenfriedhof** – in der aktuellen Welt gibt es ihn nicht mehr (früher ein Inselbiom, `BiomeType.DragonGraveyard`).
      **Offen**: welche Rolle er im Spiel bekommt und wo er liegt. Danach anpassen: Der Knochenfürst haust so lange nur im Wald,
      und das Bruchstück „Mondsichel“ (`letzteernte_1`) nennt den Drachenfriedhof als Fundort (`LegendaryCatalog.cs`)
- [ ] **Höhlen mit Innenleben** als eigene kleine Orte, mit Kammern, Gegnern und Schätzen. Baut auf den Tunneln durch
      Massive auf (`Docs/Gelaende_Zielbild.md`)
- [ ] **Mehr Aktivitäten in der Welt** – es ist noch zu wenig zu tun. **Erst gemeinsam diskutieren**
- [ ] **Obelisken** (wie im Hauptmenübild) stehen in der Welt und verlängern aktiviert die Rundenzeit; eine Runde endet
      fest mit dem Tod des Bosses. **Offen**: wie viel Zeit je Obelisk, was das Aktivieren kostet (Prüfung wie bei den
      Bannstelen?), was passiert, wenn die Zeit abläuft, ohne dass der Boss tot ist
- [ ] **Fluchschmiede** – Gegenstück zu den legendären Schmieden: Ausrüstung verfluchen, gibt starke Boni, aber immer
      auch einen Nachteil (später evtl. auch Fähigkeiten verändern). Ziel: auf einen Spielstil zugeschnittene Builds.
      **Offen**: Fluch-Katalog, Kosten, umkehrbar?, wie oft je Gegenstand

## Grafik und Animationen

- [ ] **Morvaines Seelenleiste** etwas dicker, mit aktueller und maximaler Anzahl als Zahl
- [ ] **Wege auf Karte und Minimap** anzeigen, mit Brücken und Furten (`Scripts/UI/Minimap.cs`, `WorldMapScreen.cs`, Wege aus `RoadMap`)
- [ ] **Bestandsaufnahme Fähigkeiten-Animationen**: Welche Fähigkeiten haben noch keine Animation, welche nur eine frühe
      mit wenig Details? Liste erstellen, dann nach Wichtigkeit nacharbeiten (Code: `Scripts/Abilities/`)
- [ ] **Charaktersprites mit Seiten- und Rückenansicht und sichtbaren Bewegungen** (Laufen, Angreifen) – **erst Weg
      klären**: Retro Diffusion o. Ä. mit Porträt als Vorlage, dann `Convert-Sprite.ps1`, oder Sprites aus Teilen
      zusammensetzen und per Code animieren (wie die Weltgrafik in `Tools/WorldArt`)
- [ ] **Rückstoß im Bogen**: Gegner fliegen bei Rückstoß ein Stück im Bogen durch die Luft. Flughöhe z als Parabel,
      Sprite um z nach oben versetzt, Schatten bleibt am Fuß (macht den Flug lesbar); auf der Spielebene läuft die
      Bewegung wie bisher. Kann den Höhenversatz der Schrägansicht nutzen (`Lift.gdshaderinc`, z. B. über `lift_air` wie bei
      Fliegern; `Docs/Gelaende.md`, Schrägansicht). Offen: stößt
      ein fliegender Gegner an Wand oder Wasser, prallt er ab oder fällt dort herunter? Bosse vermutlich ohne Bogen

## Gräber

Code: `Scripts/World/Tombs/` · Hinweis: `Scripts/UI/TombGlowHint.cs`

Stand heute: Feste Grabplätze – die Welt ist in Zellen von 220 Kacheln geteilt, jede hat höchstens ein Grab. Es liegt auf
einer Insel in Friedhofsgröße vor dem Steg eines gewöhnlichen Seedorfs, das dadurch zum Fährdorf wird
(`TombManager.ComputeAtVillage`, `FerryRoute`, `Ferry`). Ohne passendes Seedorf gibt es in der Zelle kein Grab.
Gräber gibt es ab Rundenbeginn, mehrere pro Runde, jedes mit eigenem Helden bzw. Bruchstück. Das Randleuchten zeigt das
nächste Grab mit totem Helden im Umkreis von 170 Kacheln.

Ablauf: Fähre zur Insel → Friedhof mit Krypta, vier Bannstelen (40 Lebensenergien je Kreis) → Tür fällt → Kryptalord →
Krypta öffnen.

- [ ] **Randleuchten nach dem Betreten aus**: Sobald man einen Friedhof betritt, verschwindet das Leuchten und kommt für
      diesen Friedhof nicht wieder, auch wenn man ihn verlässt, ohne den Helden zu befreien (auch nach dem Laden)
      (Code: `TombManager.NearestHeroTomb`, `TombGlowHint`)
- [ ] Grabfortschritt geht verloren, wenn die Gruppe weit weggeht (Stelen/Ladung nicht gespeichert) – speichern!
- [ ] Sounds für Bannkreis-Explosion, umfallende Kryptatür und Kryptalord-Ansturm (nutzen vorerst vorhandene)
- [ ] Grabarten variieren (andere Prüfungen als die Bannstelen) – **erst gemeinsam diskutieren**

## Wasser

Code: `Scripts/World/WaterMap.cs` · Stege: `WaterMap.AddPassage` · Inseln: `Scripts/World/Tombs/IslandManager.cs` ·
Rettung: `Scripts/World/WaterGuard.cs` · Fährmann: `Tools/WorldArt/CampGen.cs` (Ferryman)

Offenes Wasser sperrt überall (Spieler und laufende Gegner), nur Stege, Brücken und Fähren führen
hinüber. Bäche und Furten sind begehbar, Eis auch; fliegende Gegner (`EnemyBase.Flying`, z. B. die Gewitterschwinge) dürfen drüber. Natürliche
Inseln (selten) bekommen bei schmaler Wasserstraße einen langen Steg, sonst eine Fähre mit bloßem Ufersteg.
Inseln, zu denen keins passt, bleiben unerreichbar – dort entstehen keine Verstecke, Türme oder Horte. Wer trotzdem im
Wasser steht (Laden, Teleport, Stoß), kommt ans nächste freie Ufer.

- [ ] **Nice to have: Wasser in Bosskämpfen** – laufende Bosse kommen nicht übers Wasser; daraus Mechaniken machen
      (z. B. Boss wirft Brocken als Trittsteine, springt ans Ufer, Spieler lockt ihn an Ufer/Stege) – **erst gemeinsam diskutieren**

## Legendäre Waffen (Waffenbruchstücke)

Code: `Scripts/Legendary/` · Entwurf: `Docs/Legendaere_Waffen.md`

- [ ] **Rusk-Waffe „Tunnel mit Felszacken“** (Angriffsbuild): Beim Tunnel-Ausweichen schießen auf dem Weg vom Einstieg
      zum Ausgang Felszacken aus dem Boden. Ansatzpunkt: `DodgeMove.TunnelFinished` (Einstieg, Ausgang).
      **Offen**: Name, Starter-Variante, Boni, Herkunft der drei Bruchstücke, Icons (zweite Waffe für Rusk)
- [ ] **Später**: weitere legendäre Waffen pro Charakter

## Legendäre Gegner

- [ ] **Besonderes Gelände um die Horte**: Die Umgebung der Spawnpunkte soll sichtbar besonders sein, z. B. ein Krater oder
      eine Waldlichtung mit so dichtem Bewuchs, dass man nur von einer Seite hineinkommt. Die Ränder betten sich in die
      Umgebung ein, insgesamt wirkt der Ort trotzdem besonders
- [ ] **Vier Angriffe je Legendärem mit erkennbarer Ausholbewegung**: An der Animation soll man sehen, welcher Angriff
      kommt, damit man wie in einem Soulslike gezielt ausweichen kann (Ansatz: `Scripts/Legendary/LegendaryFoeBrain.cs`).
      Dazu Lauf- und Angriffsanimationen (Sprites: `Tools/EnemyArt/Export-LegendaryFoes.ps1`)
- [ ] **Später: Questlines** – Bruchstücke und Legendäre Gegner in Questketten einbinden
  (Wirt erzählt schon Gerüchte über unentdeckte Horte; offen z. B.: Schmiede erzählt die Geschichte der Waffe, Aufträge mit Folgeschritten)

## Gegner-Synergien

Vorschau: `Docs/Gegner/Gegner_Vorschau.png` · Code: `Scripts/Combat/Enemies/` · Sprites: `Tools/EnemyArt/Export-Enemies.ps1`

- [ ] Endgültige Sprites (z. B. Retro Diffusion, dann `Convert-Sprite.ps1`) + Lauf-/Angriffsanimationen
      (Rudelführer, Seelenbinder und Sprengkäfer nutzen noch eingefärbte Platzhalter: Grundgegner, Knochenrufer, Borkenwächter)
- [ ] Biom-Grundgegner (`Tools/EnemyArt/Export-BiomeEnemies.ps1`): Animationen, je Biom mehr als eine Art, eigenes Verhalten
      (bisher nur andere Werte); Wiese, Hochweide, Asche- und Übergangsbiome nutzen noch den alten Grundgegner
- [ ] Biom-Varianten der Unterstützer (z. B. Frost-Moosmutter, Wüsten-Spucker als Standard nur in der Wüste)
      – **offen**: welche Varianten je Biom, nur andere Werte/Farben oder eigene Effekte?

## Fähigkeiten als Elementarbending

Alle Charaktere kämpfen mit Elementarbending (feste Formen je Element, Morvaine: Seelen). Details: `Docs/Elementarbending.md`.

- [ ] Offene Punkte aus der Durchsicht entscheiden: Scherenschnitt (Papier → Wind?), Knochenspeer, Blutpakt (→ Seelenpakt?)
- [ ] **Zielfähigkeiten visieren selbst an**: Fähigkeiten, für die man heute zielen muss, sollen auch einfach den nächsten
      Gegner anvisieren (Code: `Scripts/Abilities/`)
