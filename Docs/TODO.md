# TODO – Survivorgame

Nur offene Entwicklungspunkte. Keine Test Todos. Erledigtes wird gelöscht – was wann gemacht wurde, steht in der Git-Historie.

## Eingang

Hier einfach formlos reinschreiben, was auffällt – ohne Sortierung, gern in Stichworten.
Claude sortiert die Punkte bei der nächsten Arbeit in die Abschnitte unten ein (und fragt bei Unklarem nach).


## Gräber

Code: `Scripts/World/Tombs/` · Hinweis: `Scripts/UI/TombGlowHint.cs`

Stand heute: Feste Grabplätze – die Welt ist in Zellen von 220 Kacheln geteilt, jede hat höchstens ein Grab (natürlicher
Platz, sonst mit 50 % ein erzwungenes Grab auf einer Insel). Gräber gibt es ab Rundenbeginn, mehrere pro Runde, jedes
mit eigenem Helden bzw. Bruchstück. Das Randleuchten zeigt das nächste Grab mit totem Helden im Umkreis von 170 Kacheln.

Ablauf: Friedhof mit Krypta, vier Bannstelen (40 Lebensenergien je Kreis) → Tür fällt → Kryptalord → Krypta öffnen.

- [ ] Grabfortschritt geht verloren, wenn die Gruppe weit weggeht (Stelen/Ladung nicht gespeichert) – speichern?
- [ ] Natürliche Grabflächen können kleiner sein als der Friedhof (1400×1000 px) – Fläche beim Platzieren erzwingen?
- [ ] Sounds für Bannkreis-Explosion, umfallende Kryptatür und Kryptalord-Ansturm (nutzen vorerst vorhandene)
- [ ] Grabarten variieren (andere Prüfungen als die Bannstelen) – **erst gemeinsam diskutieren**

## Legendäre Waffen (Waffenbruchstücke)

Code: `Scripts/Legendary/` · Entwurf: `Docs/Legendaere_Waffen.md`

- [ ] **Rusk-Waffe „Tunnel mit Felszacken“** (Angriffsbuild): Beim Tunnel-Ausweichen schießen auf dem Weg vom Einstieg
      zum Ausgang Felszacken aus dem Boden. Ansatzpunkt: `DodgeMove.TunnelFinished` (Einstieg, Ausgang).
      **Offen**: Name, Starter-Variante, Boni, Herkunft der drei Bruchstücke, Icons (zweite Waffe für Rusk)
- [ ] **Später**: weitere legendäre Waffen pro Charakter

## Legendäre Gegner

- [ ] Lauf-/Angriffsanimationen der Legendären (Sprites: `Tools/EnemyArt/Export-LegendaryFoes.ps1`)
- [ ] **Später: Questlines** – Bruchstücke und Legendäre Gegner in Questketten einbinden
  (Wirt erzählt schon Gerüchte über unentdeckte Horte; offen z. B.: Schmiede erzählt die Geschichte der Waffe, Aufträge mit Folgeschritten)

## Milestone: Welt im Stilprobe-Stil

Neue Weltgrafik (Option „Neue Weltgrafik (Probe)“): Boden-Shader aus der Biomkarte, Sprites aus `Tools/WorldArt`.

- [ ] **Gebirgsklippen blockieren** (entschieden: Gebirge nur über die Hänge betretbar). Wand und Hänge sind bisher nur
      Grafik im Boden-Shader; Kollision muss dieselbe Kante nutzen (Gegner dann über die Wegfindung unten)
- [ ] **Wegfindung für Gegner** (entschieden): Gegner laufen um Hindernisse herum statt hineinzulaufen – Klippen,
      Häuser, Dorfmauern, Krypta, Bäume/Felsen. Grobes Navigationsraster bzw. Fluss-Feld zum Spieler, damit es mit vielen
      Gegnern gleichzeitig günstig bleibt; Bosse/Kryptalord-Ansturm berücksichtigen
- [ ] **Gegner kollidieren mit Objekten im Feld** (entschieden): bisher prüft nur der Spieler die SolidLayer – Gegner
      sollen generell mit Bäumen, Felsen, Gebäuden und Zäunen kollidieren (abhängig von der Wegfindung, sonst bleiben sie hängen)
- [ ] Wasser selbst blockiert den Spieler noch nicht – **Entscheidung offen**: Heldengräber, Drachenfriedhöfe und
      erzwungene Gräber liegen teils auf Inseln (Schwimmen erlauben? Brücken/Furten?)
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
