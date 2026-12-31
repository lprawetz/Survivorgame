# Legendäre Waffen

Stand 2026-12-12 · **Im Spiel** (Code: `Scripts/Legendary/`, Varianten: `Scripts/Abilities/Characters/LegendaryStarters.cs`). Icons: `Assets/UI/Items/Legendary/`.
Vorschau: `Docs/Legendaere_Waffen_Vorschau.png` (pro Zeile: Waffe, dann die Bruchstücke 1–3).
Die Icons erzeugt `Tools/gen_legendary_icons.js`. Sie sind 32×32 groß, nutzen nur Palette B ohne Dithering, haben den Umriss Neutral_1 und Licht von oben links. Die Bruchkante der Bruchstücke glimmt in der Akzentfarbe der Waffe.

## Grundregeln

- Pro Charakter gibt es vorerst **eine** Waffe. Weitere folgen später.
- Jede Waffe hat **3 Bruchstücke**: Kopf bzw. Klinge, Schaftstück bzw. Mitte, Griff.
- Bruchstücke liegen im Rucksack und gehen bei Rundenende verloren, **außer sie liegen in einer Dorftruhe**. Alle Truhen bilden einen gemeinsamen Speicher.
- Neu geschmiedet wird nur an einer **Legendären Schmiede**. Danach ist die Waffe für den Charakter dauerhaft freigeschaltet und wird bei der Charakterauswahl ausgerüstet.
- Eine Waffe **ersetzt die Starterattacke** durch eine Variante und gibt **zwei Boni** für einen Spielstil.
  - Sie ist ein Seitenschritt mit klarer Richtung, kein reiner Schadensaufschlag.
  - Starke Varianten haben einen kleinen Nachteil.

## Dropquellen (Richtwert: 1 Bruchstück alle 2–3 Runden)

| Quelle | Chance |
|---|---|
| Grab eines bereits befreiten Helden | Statt eines gefangenen Helden ruft manchmal das Grab eines befreiten (20 %, sind alle frei: 40 %). Es enthält sicher das Griff-Bruchstück seiner Waffe. |
| Legendärer Gegner | 20 % auf sein „Leib-Bruchstück“, sonst 5 % auf ein beliebiges fehlendes |
| Gewitterschwinge (Boss) | 6 % auf ein beliebiges fehlendes |
| Champions | 0,3 % auf ein beliebiges fehlendes |
| Schatz-Caches | 1,5 % auf ein beliebiges fehlendes |

Neu schmieden kostet 500 Gold (zahlt der Spieler an der Esse). Alle drei Bruchstücke müssen dafür im Rucksack liegen. Legendäre Gegner kehren 4 geschaffte Runden nach ihrer Niederlage zurück.

Es fallen nur Bruchstücke, die dem Spieler noch fehlen. Das gilt gezählt über Rucksack, Truhe und bereits geschmiedete Waffen.

---

## Esmeralda – **Vaelithra, Zepter der Letzten Sonne**
*Spielstil: Brand und Flächen.* Akzent: Feuer.

> Als die Sonnenkönigin fiel, zerbrach ihr Zepter in drei Teile. Man sagt, die Krone glüht bis heute.

- **Starterattacke: Feuerball → „Sonnenfunke“.**
  - Der Feuerball hinterlässt beim Einschlag eine Glutlache: Radius 40, 2 s, 20 % Schaden pro Sekunde, setzt Brand.
  - Nachteil: Direktschaden −15 %.
- **Bonus 1:** Brand-Stapel verursachen +20 % Schaden.
- **Bonus 2:** Die Glut-Explosion löst einen Stapel früher aus.

| # | Bruchstück | Teil | Leib-Bruchstück von |
|---|---|---|---|
| 1 | **Sonnenkrone** | Kopf mit Glutjuwel | Legendärer Gegner im Vulkan |
| 2 | **Glutader** | Schaftstück | Legendärer Gegner in der Aschebene |
| 3 | **Aschegriff** | Griff | Esmeraldas Grab |

## Rusk – **Grollmund, Hammer des Bergkönigs**
*Spielstil: Tank, Stillstehen, Kontrolle.* Akzent: Lava.

> Der Bergkönig schlug damit Täler in die Welt. Im Kopf schläft noch ein Grollen.

- **Starterattacke: Steinwurf → „Grollschlag“.**
  - Der Stein schlägt als Fels ein: Schockwelle mit Radius 70 und 70 % Schaden.
  - Getroffene sind 0,5 s betäubt, Bosse nicht.
  - Nachteil: Abklingzeit +40 %.
- **Bonus 1:** Steinhaut baut sich 30 % schneller auf.
- **Bonus 2:** Bei voller Steinhaut gibt es +10 % Schadensreduktion.

| # | Bruchstück | Teil | Leib-Bruchstück von |
|---|---|---|---|
| 1 | **Grollkopf** | Hammerkopf mit Lavarune | Legendärer Gegner im Gebirge |
| 2 | **Runenstiel** | Schaftstück | Legendärer Gegner am Eisberg |
| 3 | **Wurzelknauf** | Griff | Rusks Grab |

## Thalira – **Nerys, Dreizack der Ersten Flut**
*Spielstil: Kontrolle und Gruppenunterstützung.* Akzent: Wasser.

> Mit Nerys rief die erste Hüterin das Meer an Land. Die Perle im Schaft singt bei Flut.

- **Starterattacke: Wasserkugel → „Gezeitenstoß“.**
  - Statt Abprallern schießt ein Wasserstrahl in einer Linie. Er durchschlägt alle Gegner, schiebt sie leicht zurück und macht sie nass.
  - Nachteil: 80 % Schaden.
- **Bonus 1:** Nasse Gegner erleiden +15 % Schaden von allen Spielern.
- **Bonus 2:** Die Flut dauert 30 % länger.

| # | Bruchstück | Teil | Leib-Bruchstück von |
|---|---|---|---|
| 1 | **Gezeitenspitze** | Dreizackkopf mit Wasserjuwel | Legendärer Gegner an See- und Meeresufern |
| 2 | **Perlenschaft** | Schaftstück | Legendärer Gegner im Sumpf |
| 3 | **Muschelknauf** | Griff | Thaliras Grab |

## Vehyr – **Himmelsriss, Bogen des Ewigen Sturms**
*Spielstil: Krits und Bewegung.* Akzent: Sturm.

> Wer die Sehne spannt, hört den Wind von morgen. Sie riss, als der Sturm verstummte.

- **Starterattacke: Windpfeil → „Sturmsalve“.**
  - Drei Pfeile im Fächer mit je 45 % Schaden. Der Durchschlag bleibt.
  - Aus der Nähe treffen alle drei, also 135 %, auf Distanz meist nur einer.
- **Bonus 1:** Krit-Schaden +25 %.
- **Bonus 2:** Bei vollem Rückenwind laufen die Abklingzeiten 10 % schneller ab.

| # | Bruchstück | Teil | Leib-Bruchstück von |
|---|---|---|---|
| 1 | **Oberer Sturmarm** | oberer Wurfarm | Legendärer Gegner in der Wüste |
| 2 | **Sturmauge** | Griff mit Sturmjuwel | Legendärer Gegner auf der Hochweide |
| 3 | **Unterer Sturmarm** | unterer Wurfarm | Vehyrs Grab |

## Morvaine – **Die Letzte Ernte**
*Spielstil: Nahkampf-Schnitter, Hinrichtung.* Akzent: Tod.

> Sie mäht nicht Korn, sondern Zeit. Jeder Schnitt ist ein Ende.

- **Starterattacke: Seelenfunke → „Seelenschnitt“.**
  - Sensenhieb im Halbkreis in Laufrichtung: Radius 90, 140 % Schaden.
  - Gegner unter 8 % Leben werden hingerichtet, Bosse nicht.
  - Jeder Kill gibt +1 Seele.
  - Nachteil: Er trifft nur im Nahkampf.
- **Bonus 1:** +1 Diener bei der Seelenernte.
- **Bonus 2:** Die Seelensturm-Schwelle sinkt um 10 %.

| # | Bruchstück | Teil | Leib-Bruchstück von |
|---|---|---|---|
| 1 | **Mondsichel** | Sensenblatt | Legendärer Gegner im Drachenfriedhof |
| 2 | **Knochenschaft** | Schaftstück mit Griffholz | Legendärer Gegner in der Eiswüste |
| 3 | **Totenknauf** | Griff mit Knochenknauf | Morvaines Grab |

---

## Balance-Notizen

- Jede Variante soll **ohne** Bonus etwa so stark sein wie die normale Starterattacke auf Stufe 1. Die Boni zählen erst im passenden Build.
- Mehr Geschosse (Vehyr) sind die stärkste Art von Bonus. Deshalb gibt es dort 45 % pro Pfeil und keinen zusätzlichen Schadensbonus.
- Die Nahkampf-Variante (Morvaine) bekommt hohen Grundschaden und Hinrichtung als Ausgleich für das Risiko.
- Nach dem ersten Testen nachjustieren. Die Werte stehen hier und noch nicht im Code.

## Aussehen der Legendären Schmiede

Ein steinerner Zwergenkönig als Hochofen, sein Maul ist die Feuerstelle. Davor liegt eine runde Bodenplatte mit Lavarinne,
Runen und Hammerzeichen, links steht ein Blasebalg, rechts ein Amboss mit schwebendem Runenhammer.

| Zustand | Was sich bewegt |
|---|---|
| Niemand da | Feuer, Lava und Funken; der Blasebalg pumpt und facht das Feuer an, der Hammer schlägt; Augen fast zu, Runen glimmen |
| Figur in der Nähe | Augen öffnen sich, Licht läuft durch die Runen |
| Alle drei Bruchstücke im Rucksack | Hammerzeichen, Kronstein und Hammerrune leuchten in der Farbe der Waffe, Flammen schlagen aus dem Schlot |
| Neu schmieden (sobald das Fenster zu ist) | drei schwere Hammerschläge mit Druckwellen, dann eine Lichtsäule in der Farbe der Waffe |

- **Sprites und Leuchtmasken** (`Assets/World/Places/Forge_*`): `Tools/WorldArt/ForgeGen.cs`, exportiert mit `Export-PlaceSprites.ps1`.
- **Feuer, Lava, Runen, Augen**: `Shaders/ForgeGlow.gdshader`. **Blasebalg, Hammer, Rauch, Funken**: `Scripts/World/Forge/LegendaryForge.cs`.
- **Bilder zum Prüfen**: `--terrain-check --seed=7 --forge=<Ordner>` (Aufruf wie in [Gelaende.md](Gelaende.md) beschrieben).
- `Forge_Hearth`, `Forge_Pillar` und `Forge_Anvil` sind die alte Fassung und werden nicht mehr benutzt.
