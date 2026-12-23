# TODO – Survivorgame

Nur offene Entwicklungspunkte. Keine Test Todos. Erledigtes wird gelöscht – was wann gemacht wurde, steht in der Git-Historie.

## Eingang

Hier einfach formlos reinschreiben, was auffällt – ohne Sortierung, gern in Stichworten.
Claude sortiert die Punkte bei der nächsten Arbeit in die Abschnitte unten ein (und fragt bei Unklarem nach).

## Großprojekt: Levelup und Upgrades neu

Code: `Scripts/Combat/ExperienceSystem.cs`, `Scripts/UI/LevelUpUI.cs`, `Scripts/Characters/CharacterData.cs`

- [ ] **Upgrades statt Attribute wählen**: Beim Levelup werden nicht mehr Attribute gewählt, sondern direkt Upgrades
      (Fläche, Projektile, Schaden, Abklingzeit, Geschwindigkeit). Attribute steigen stattdessen fest mit jedem Levelup,
      je Charakter unterschiedlich gewichtet. **Offen**: Verhältnis zu den Fähigkeits-Upgrades im selben Menü, Wertebereiche
- [ ] **Seltenheitsgrade für Upgrades**: normal, magisch, selten, heilig – je höher, desto stärker die Wertesteigerung.
      **Offen**: Wahrscheinlichkeiten (Glück? Spielzeit?), Farben passend zu den Item-Seltenheiten

## Großprojekt: Mehr zu tun in der Welt

- [ ] **Mehr Aktivitäten in der Welt** – es ist noch zu wenig zu tun. **Erst gemeinsam diskutieren**
- [ ] **Obelisken** (wie im Hauptmenübild) stehen in der Welt und verlängern aktiviert die Rundenzeit; eine Runde endet
      fest mit dem Tod des Bosses. **Offen**: wie viel Zeit je Obelisk, was das Aktivieren kostet (Prüfung wie bei den
      Bannstelen?), was passiert, wenn die Zeit abläuft, ohne dass der Boss tot ist
- [ ] **Fluchschmiede** – Gegenstück zu den legendären Schmieden: Ausrüstung verfluchen, gibt starke Boni, aber immer
      auch einen Nachteil (später evtl. auch Fähigkeiten verändern). Ziel: auf einen Spielstil zugeschnittene Builds.
      **Offen**: Fluch-Katalog, Kosten, umkehrbar?, wie oft je Gegenstand

## Grafik und Animationen

- [ ] **Bestandsaufnahme Fähigkeiten-Animationen**: Welche Fähigkeiten haben noch keine Animation, welche nur eine frühe
      mit wenig Details? Liste erstellen, dann nach Wichtigkeit nacharbeiten (Code: `Scripts/Abilities/`)
- [ ] **Charaktersprites mit Seiten- und Rückenansicht und sichtbaren Bewegungen** (Laufen, Angreifen) – **erst Weg
      klären**: Retro Diffusion o. Ä. mit Porträt als Vorlage, dann `Convert-Sprite.ps1`, oder Sprites aus Teilen
      zusammensetzen und per Code animieren (wie die Weltgrafik in `Tools/WorldArt`)

## Gräber

Code: `Scripts/World/Tombs/` · Hinweis: `Scripts/UI/TombGlowHint.cs`

Stand heute: Feste Grabplätze – die Welt ist in Zellen von 220 Kacheln geteilt, jede hat höchstens ein Grab (natürlicher
Platz, sonst mit 80 % eine Grabinsel mitten in einem See). Gräber liegen nur in offenem Wasser auf einer Insel in
Friedhofsgröße; zu jedem gehört ein Fährdorf am Ufer mit Fähre (`FerryRoute`, `Ferry`), sonst gibt es dort kein Grab.
Gräber gibt es ab Rundenbeginn, mehrere pro Runde, jedes mit eigenem Helden bzw. Bruchstück. Das Randleuchten zeigt das
nächste Grab mit totem Helden im Umkreis von 170 Kacheln.

Ablauf: Fähre zur Insel → Friedhof mit Krypta, vier Bannstelen (40 Lebensenergien je Kreis) → Tür fällt → Kryptalord →
Krypta öffnen.

- [ ] Grabfortschritt geht verloren, wenn die Gruppe weit weggeht (Stelen/Ladung nicht gespeichert) – speichern!
- [ ] Sounds für Bannkreis-Explosion, umfallende Kryptatür und Kryptalord-Ansturm (nutzen vorerst vorhandene)
- [ ] Grabarten variieren (andere Prüfungen als die Bannstelen) – **erst gemeinsam diskutieren**

## Wasser

Code: `Scripts/World/WaterMap.cs` · Stege: `WaterMap.AddPassage` · Inseln: `Scripts/World/Tombs/IslandManager.cs` ·
Rettung: `Scripts/World/WaterGuard.cs` · Fährmann: `Tools/WorldArt/CampGen.cs` (Ferryman)

Offenes Wasser sperrt überall (Spieler und laufende Gegner, nur mit neuer Weltgrafik), nur Stege und Fähren führen
hinein. Eis bleibt begehbar, fliegende Gegner (`EnemyBase.Flying`, z. B. die Gewitterschwinge) dürfen drüber. Natürliche
Inseln (auch Drachenfriedhöfe) bekommen bei schmaler Wasserstraße einen langen Steg, sonst eine Fähre mit bloßem Ufersteg.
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

## Milestone: Welt im Stilprobe-Stil

Neue Weltgrafik (Option „Neue Weltgrafik (Probe)“): Boden-Shader aus der Biomkarte, Sprites aus `Tools/WorldArt`.

- [ ] **Gebirge neu: Berge als Kulisse mit Pässen** – Richtung steht: Gebirge sind weitgehend unbegehbare, hoch
      aufragende Massive (Höhenkarte aus dem Seed, schräg von oben mit leichter Perspektive gezeichnet, Licht,
      Schlagschatten, Schnee, Dunst). Vereinzelt führen schmale Pässe wie Schlauchlevel hindurch; dort und dahinter
      entstehen kleine besondere Bereiche mit passender Kulisse (Arenen Legendärer Gegner, Legendäre Schmieden).
      Aussichtspunkte auf den Pässen zeigen im Dunst einen erreichbaren Ort. Perspektive bleibt Draufsicht.
      **Stilprobe**: `Scenes/Probe/MountainProbe.tscn` (Code: `Scripts/World/Mountains/MountainProbe.cs`,
      `Shaders/MountainTerrain.gdshader`, `MountainSprite.gdshader`, `MountainCommon.gdshaderinc`).
      Stand, Entscheidungen und Schwächen: `Docs/Gebirge_Technik.md`; Regeln: `Docs/Generierungsregeln.md`.
      **Offen**: Probe weiter begutachten; dann Einbau in die echte Welt (ersetzt `CliffMap`, Gegner/Geschosse/Sortierung an
      der Höhenkarte, Platzierung von Dörfern, Gräbern, Horten, Schmieden); weitere Geländeformen (Tafelberge,
      Krater, Flusstäler) danach
- [ ] **Gebirgsprobe: zu viele verworfene Seeds** – oft ist ein Bereich nicht erreichbar oder es passen keine drei
      Bereiche ins Massiv, dann wird der nächste Seed probiert (Erzeugen bis zu 14 s). Liegt nicht an den
      Generierungsregeln (mit und ohne Bäche gleich). Ursache suchen (zu steile Pässe? Bereiche zu groß für das
      Massiv?) und den Plan so bauen, dass er fast immer im ersten Versuch passt. Testen mit `--check=…`
      (siehe `Docs/Generierungsregeln.md`)
- [ ] Danach: alte Kachelgrafik entfernen, neue Welt als Standard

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
