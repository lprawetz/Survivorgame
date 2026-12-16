# Skilltrees pro Charakter

Stand 2026-12-12. **Alpha ist umgesetzt** (Code: `Scripts/Progression/`, Menü: Sammlung → Held anklicken).
Werte sind erste Annahmen und noch nicht im Spiel getestet.

Zwischen den Runden gibt jeder Charakter in der **Sammlung** seine **Erinnerungen** in seinem eigenen Skilltree aus.
Der Baum verstärkt Fähigkeiten und das Merkmal, die Schlusssteine verändern den Spielstil.

---

## 0. Netz-Version (aktuell, ersetzt Ränge und Stufen-Freischaltung)

Der Baum ist seit 2026-12-12 ein **vernetzter Skilltree im Path-of-Exile-Stil** (Code: `SkillGraph.cs`, Menü: `SkillTreeMenu.cs`).

- **Einzelne Punkte statt Ränge:** Jeder Katalog-Knoten unten ist eine **Kette** aus so vielen Punkten, wie er Ränge hat. Jeder Punkt gibt den Wert einmal; der letzte Punkt einer Kette ist ein größerer **Kernpunkt**.
- **Lernen:** Nur Punkte, die mit dem **Ursprung** (Mitte) oder einem gelernten Punkt verbunden sind. Die Stufen-Freischaltung über ausgegebene Erinnerungen entfällt, der Weg durchs Netz ersetzt sie.
- **Kosten** wie bisher steigend je Kette: Der n-te Punkt einer Kette kostet Grundkosten × n, egal in welcher Reihenfolge. Ein voller Baum kostet deshalb weiter ~810 (≥ 50 Runden).
- **Nur ein Schlussstein** pro Charakter (bleibt).
- **Aufbau:** Innerer Ring aus Fokus, Zähigkeit und Goldader um den Ursprung. Drei Äste nach außen (oben, rechts unten, links unten): zwei Ketten Stufe 1, zwei Ketten Stufe 2, eine Kette Stufe 3, Schlussstein. **Brücken** (Wanderer, Sammler, Glückspilz) verbinden die Stufe-2-Ketten benachbarter Äste.
- **Bedienung:** Normalmodus mit einem Cursor, der von Punkt zu Punkt springt. **Flugmodus** (Y / F / Tab): frei fliegen und zoomen, die Bildmitte ist der Cursor. A rastet auf dem Punkt unter dem Fadenkreuz ein.
- **Alte Spielstände:** Gelernte Ränge werden einmalig voll erstattet und können neu verteilt werden.

Die Abschnitte unten beschreiben die Werte der Knoten weiter richtig. Die Regeln zu Rängen und Stufen-Freischaltung gelten nicht mehr.

## 1. Grundregeln (Alpha)

**Währung: Erinnerungen.** Jeder Spieler verdient sie für den Charakter, den er spielt. Sie werden sofort gespeichert.

| Quelle | Erinnerungen |
|---|---|
| je 10 überlebte Minuten | +1 (höchstens 6 pro Runde) |
| Gewitterschwinge besiegt | +5 |
| Jagdauftrag erfüllt (Wirt) | +1 |
| Held aus einem Grab befreit | +2 |

Eine normale Runde (30 Minuten, Boss, etwa 3 Jagdaufträge) bringt rund 11 Erinnerungen, eine sehr starke lange Runde (60 Minuten, 5 Aufträge) etwa 16.

**Aufbau eines Baums:**
- **Wurzeln** (bei allen gleich): 6 Knoten, frei wählbar, 1 Erinnerung je Rang.
- **Drei Äste** mit je 2 Knoten Stufe 1, 2 Knoten Stufe 2, 1 Knoten Stufe 3 und einem **Schlussstein**.
- **Mehrere Ränge:** Fast jeder Knoten kann mehrfach gelernt werden (bis 5 Ränge).
- **Kosten steigen mit jedem Rang:** Rang n kostet Grundkosten × n. Grundkosten: Wurzeln und Stufe 1 = 3, Stufe 2 = 6, Stufe 3 = 10, Schlussstein = 30 (ein Rang). Ein Stufe-1-Knoten kostet also 3, 6, 9, 12, 15 – zusammen 45.
- **Freischalten:** Eine Stufe öffnet sich über Erinnerungen, die im selben Ast schon ausgegeben sind: Stufe 2 ab 15, Stufe 3 ab 45, Schlussstein ab 90.
- **Nur ein Schlussstein** pro Charakter.
- **Zurücksetzen** ist kostenlos und erstattet alles (zweimal drücken).

**Umfang:** Ein voller Baum (mit einem Schlussstein) kostet 804–822 Erinnerungen. Das sind etwa 74 normale oder 51 sehr starke Runden pro Charakter – mindestens 50 Runden bis zum Maximum. Den ersten Schlussstein erreicht man nach etwa 10 Runden.

**Bedienung:** A/Klick lernt einen Rang, X setzt zurück, LB/RB (Tastatur Q/E) wechselt den Charakter, B/Esc geht zurück.

---

## 2. Wurzeln (bei allen Charakteren gleich)

| Knoten | Ränge | Je Rang |
|---|---|---|
| Fokus | 5 | +1 Hauptattribut (Intelligenz bzw. Stärke) zu Rundenbeginn |
| Zähigkeit | 5 | +1 Konstitution zu Rundenbeginn |
| Wanderer | 3 | +1 Ausdauer zu Rundenbeginn |
| Goldader | 5 | +5 % Gold |
| Sammler | 3 | +20 % Materialfunde (der beste Wert der Gruppe zählt) |
| Glückspilz | 2 | 1× kostenlos „Neu würfeln“ pro Runde |

---
## 3. Esmeralda – Glut (Feuer, magisch, Intelligenz)

Ihr Kern: Brand stapelt sich bis 5, bei 5 Stapeln explodiert der Gegner und steckt Nachbarn an.

### Knoten (Alpha, umgesetzt)
| Ast | Stufe | Knoten | Ränge | Je Rang |
|---|---|---|---|---|
| Flächenbrand | Stufe 1 | Schwelbrand | 5 | Glut-Explosion +6 % Fläche |
| Flächenbrand | Stufe 1 | Saatkorn | 5 | Glutsaat +6 % Schaden, +1 Samen je 2 Ränge |
| Flächenbrand | Stufe 2 (ab 15) | Lauffeuer | 2 | Glut-Explosion setzt +1 Brand-Stapel bei Nachbarn |
| Flächenbrand | Stufe 2 (ab 15) | Glutregen | 3 | Funkenregen +1 Einschlag, brennender Boden +10 % Dauer |
| Flächenbrand | Stufe 3 (ab 45) | Glutkern | 3 | Glut-Explosion +15 % Schaden |
| Flächenbrand | **Schlussstein (ab 90)** | **Feuersbrunst** | 1 | Gegner explodieren schon bei 4 Brand-Stapeln. Direktschaden aller Fähigkeiten −15 %. |
| Funkenflug | Stufe 1 | Flammenzunge | 5 | Feuerball +6 % Schaden |
| Funkenflug | Stufe 1 | Federkiel | 5 | Phönixfeder +8 % Schaden, +5 % Reichweite |
| Funkenflug | Stufe 2 (ab 15) | Zwillingsfunke | 2 | Feuerball +1 Projektil |
| Funkenflug | Stufe 2 (ab 15) | Federsturm | 2 | Phönixfeder +1 Feder |
| Funkenflug | Stufe 3 (ab 45) | Hitzeflimmern | 3 | Alle Fähigkeiten −4 % Abklingzeit |
| Funkenflug | **Schlussstein (ab 90)** | **Funkenspalter** | 1 | Tötet ein Feuerball einen Gegner, springen 2 Funken (50 % Schaden) auf Gegner in der Nähe. |
| Flammenherz | Stufe 1 | Kronenglanz | 5 | Kronenflammen +8 % Schaden |
| Flammenherz | Stufe 1 | Glühende Haut | 5 | +1 Konstitution zu Rundenbeginn |
| Flammenherz | Stufe 2 (ab 15) | Sonnenkranz | 2 | Kronenflammen +1 Flamme |
| Flammenherz | Stufe 2 (ab 15) | Drachenlunge | 3 | Flammenatem +10 % Länge, +10 % Schaden |
| Flammenherz | Stufe 3 (ab 45) | Aschenerbe | 3 | Erbe der Asche +15 % Fläche, +10 % Bonus je brennendem Gegner |
| Flammenherz | **Schlussstein (ab 90)** | **Phönixglut** | 1 | Einmal pro Runde: Ein tödlicher Treffer lässt Esmeralda mit 40 % Leben in einer großen Glut-Explosion wieder aufstehen. |

### Builds
**Kettenbrand** (Ast Flächenbrand)
- **Fähigkeiten:** Funkenregen → Glutsturm, Glutsaat → Streufeuer, Erbe der Asche → Fegefeuer, dazu Feuerball
- **Gegenstände:** Asche-Set (Int/Will; Totenruf-Geister verteilen zusätzlich Treffer), Sturmauge, Knochenring
- **Spielweise:** Möglichst viele Gegner gleichzeitig anzünden und die Explosionen durch die Menge ketten lassen. Willenskraft vergrößert Aura und Einschläge.

**Sonnenkönigin** (Ast Funkenflug)
- **Fähigkeiten:** Feuerball → Sonnenkugel, Phönixfeder → Phönix (heilt bei Rückkehr), Flammenatem → Drachenatem
- **Gegenstände:** Bernsteinamulett, Knochenring, Siegelring (reine Intelligenz)
- **Spielweise:** Wenige, sehr starke Treffer, mit dem rechten Stick gezielt. Phönix gibt ihr die Heilung, um auf Abstand zu bleiben.

**Flammenwirbel** (Ast Flammenherz)
- **Fähigkeiten:** Kronenflammen → Flammenwirbel, Flammenatem → Feuerwirbel, Erbe der Asche → Aschenkrone
- **Gegenstände:** Kharad-Set (Konstitution; Erdspalte sprengt sie frei), Kettengürtel der Wacht, Eisenringe
- **Spielweise:** Mitten in die Gegner laufen und alles um sie herum brennt. Phönixglut fängt Fehler auf.

---

## 4. Rusk – Steinhaut (Erde, physisch, Konstitution)

Sein Kern: Steht er still, baut er bis zu 40 % Schadensreduktion auf.

### Knoten (Alpha, umgesetzt)
| Ast | Stufe | Knoten | Ränge | Je Rang |
|---|---|---|---|---|
| Bollwerk | Stufe 1 | Granit | 5 | Steinhaut baut sich 10 % schneller auf |
| Bollwerk | Stufe 1 | Stampfen | 5 | Erdstampfer +8 % Schaden, +4 % Fläche |
| Bollwerk | Stufe 2 (ab 15) | Schieferhaut | 3 | Steinhaut-Maximum +3 % |
| Bollwerk | Stufe 2 (ab 15) | Dornenkleid | 3 | Dornenpanzer +15 % Rückwurf, +10 % Schaden |
| Bollwerk | Stufe 3 (ab 45) | Tiefenruf | 3 | Ruf der Tiefe +12 % Fläche, −6 % Abklingzeit |
| Bollwerk | **Schlussstein (ab 90)** | **Berg** | 1 | Bei voller Steinhaut bebt alle 4 s die Erde um Rusk. Dafür zerfällt die Steinhaut beim Laufen doppelt so schnell. |
| Steinschlag | Stufe 1 | Wurfarm | 5 | Steinwurf +6 % Schaden |
| Steinschlag | Stufe 1 | Felsbrocken | 5 | Rollender Fels +8 % Schaden, +6 % Größe |
| Steinschlag | Stufe 2 (ab 15) | Steinhagel | 2 | Steinwurf +1 Stein |
| Steinschlag | Stufe 2 (ab 15) | Lawine | 2 | Rollender Fels +1 Fels |
| Steinschlag | Stufe 3 (ab 45) | Wucht | 3 | Alle Fähigkeiten +5 % Schaden |
| Steinschlag | **Schlussstein (ab 90)** | **Erdrutsch** | 1 | Treffer von Steinwurf und Rollendem Fels verlangsamen Gegner 2 s lang um 40 %. |
| Erdhüter | Stufe 1 | Erzgänge | 5 | Erzader +10 % Schild pro Sekunde |
| Erdhüter | Stufe 1 | Bergblut | 5 | +1 Konstitution zu Rundenbeginn |
| Erdhüter | Stufe 2 (ab 15) | Kristallader | 2 | Erzader +1 Kristall |
| Erdhüter | Stufe 2 (ab 15) | Mauerwerk | 3 | Steinwall +1 Säule, +10 % Dauer |
| Erdhüter | Stufe 3 (ab 45) | Urgestein | 3 | +2 % Schadensreduktion |
| Erdhüter | **Schlussstein (ab 90)** | **Kristallherz** | 1 | Solange Rusk einen Schild trägt, verursacht er 25 % mehr Schaden. Erzader-Schilde +30 %. |

### Builds
**Fels in der Brandung** (Ast Bollwerk)
- **Fähigkeiten:** Ruf der Tiefe → Tiefenschlag, Dornenpanzer → Stachelhaut, Erdstampfer → Erdbeben, Steinwall → Splitterwall
- **Gegenstände:** Kettengürtel der Wacht, Blutstein-Anhänger, Eisenringe. **Nicht** das Kharad-Set: Die Erdspalte stößt Gegner weg, und das arbeitet gegen das Heranziehen.
- **Spielweise:** Alles heranziehen, stehen bleiben und Berührungen bestrafen. Der klassische „Turm".

**Steinhagel** (Ast Steinschlag)
- **Fähigkeiten:** Steinwurf → Steinhagel, Rollender Fels → Geröll, Steinwall → Festung (Deckung beim Werfen)
- **Gegenstände:** Königliches Erbe (Stärke; Feuersturm hält den Nahbereich frei), Siegelring, Ring der Böen (kürzere Abklingzeiten)
- **Spielweise:** Hinter den eigenen Mauern bleiben und Steine und Felsen durch die Reihen schicken.

**Hüter der Gruppe** (Ast Erdhüter, ideal im Koop)
- **Fähigkeiten:** Erzader → Kristallhain, Steinwall → Festung, Ruf der Tiefe (holt Gegner von Mitspielern weg), Dornenpanzer → Granithaut
- **Gegenstände:** Spiegelsee-Set (Heilende Flut für alle), Ledergürtel
- **Spielweise:** Zone bauen, in der die Gruppe sicher steht. Rusk hält die Gegner auf sich.

---

## 5. Thalira – Gezeiten (Wasser, magisch, Intelligenz)

Ihr Kern: Alle 8 s wechselt sie zwischen Flut (+25 % Schaden) und Ebbe (heilt, Treffer verlangsamen).

### Knoten (Alpha, umgesetzt)
| Ast | Stufe | Knoten | Ränge | Je Rang |
|---|---|---|---|---|
| Springflut | Stufe 1 | Hochwasser | 5 | Flut +3 % Schaden |
| Springflut | Stufe 1 | Wasserkraft | 5 | Wasserkugel +6 % Schaden |
| Springflut | Stufe 2 (ab 15) | Abpraller | 3 | Wasserkugel +1 Abpraller |
| Springflut | Stufe 2 (ab 15) | Brandung | 3 | Gezeitenwelle +10 % Fläche, +8 % Schaden |
| Springflut | Stufe 3 (ab 45) | Mondzug | 3 | Alle Fähigkeiten −4 % Abklingzeit |
| Springflut | **Schlussstein (ab 90)** | **Ewige Flut** | 1 | Es herrscht immer Flut. Dafür heilen die Gezeiten nicht mehr. |
| Strömung | Stufe 1 | Wirbel | 5 | Strudel +8 % Dauer, +5 % Fläche |
| Strömung | Stufe 1 | Nieselregen | 5 | Regenschleier +8 % Anfälligkeit |
| Strömung | Stufe 2 (ab 15) | Doppelstrudel | 1 | Strudel +1 |
| Strömung | Stufe 2 (ab 15) | Wolkenbruch | 3 | Regenschleier +10 % Fläche, +10 % Dauer |
| Strömung | Stufe 3 (ab 45) | Spiegelung | 2 | Spiegelbild +1 Abbild, +10 % Dauer |
| Strömung | **Schlussstein (ab 90)** | **Sog** | 1 | Treffer bei Ebbe ziehen Gegner zu Thalira heran und verlangsamen sie um 40 % statt 20 %. |
| Quellhüterin | Stufe 1 | Stille Ebbe | 5 | Ebbe heilt 15 % mehr |
| Quellhüterin | Stufe 1 | Quellwasser | 5 | Heilquelle +10 % Heilung |
| Quellhüterin | Stufe 2 (ab 15) | Tränenfluss | 3 | Tränen der Erinnerung +10 % Tropfchance |
| Quellhüterin | Stufe 2 (ab 15) | Klarheit | 3 | +1 Willenskraft zu Rundenbeginn |
| Quellhüterin | Stufe 3 (ab 45) | Lebensquell | 3 | Heilquelle +12 % Fläche, −6 % Abklingzeit |
| Quellhüterin | **Schlussstein (ab 90)** | **Quellherz** | 1 | Heilung über das volle Leben hinaus wird zu einem Schild (bis 30 % des max. Lebens). |

### Builds
**Mahlstrom** (Ast Strömung)
- **Fähigkeiten:** Strudel → Mahlstrom, Regenschleier → Platzregen, Gezeitenwelle → Doppelte Gezeit, dazu Wasserkugel
- **Gegenstände:** Sturmauge, Spiegelsee-Set (Willenskraft vergrößert Strudel und Regen)
- **Spielweise:** Gegner zusammenziehen, nass und anfällig machen und dann mit dem Mahlstrom zerdrücken. Die Gezeiten bestimmen den Takt: Bei Flut auslösen.

**Spiegelsaal** (Äste Strömung und Quellhüterin)
- **Fähigkeiten:** Spiegelbild → Spiegelsaal, Strudel, Heilquelle → Stille Wasser
- **Gegenstände:** Set der offenen Winde (Windstoß zum Ausweichen), Ring der Böen, Sturmschärpe
- **Spielweise:** Abbilder als Köder legen und sich zurückziehen. Mit dem Schlussstein Sog zieht jeder Treffer bei Ebbe die Gegner zusätzlich in Strudel und Regen.

**Gezeitenpriesterin** (Ast Quellhüterin, Koop-Heilerin)
- **Fähigkeiten:** Heilquelle → Lebensquell (folgt ihr), Tränen der Erinnerung → Kristalltränen, Wasserkugel → Zwillingsquelle
- **Gegenstände:** Spiegelsee-Set, Eisenringe, Ledergürtel
- **Spielweise:** Die Gruppe am Leben halten. Überheilung wird zu Schild und dann zu Schaden.

**Koop-Synergie:** Nasse Gegner mit Esmeraldas Feuer erzeugen Dampf (Element-Reaktion). Ein Mahlstrom-Thalira und eine Kettenbrand-Esmeralda ergänzen sich also direkt.

---

## 6. Vehyr – Rückenwind (Wind, physisch, Stärke)

Sein Kern: Dauernde Bewegung bringt bis +25 % Tempo und +15 % Krit-Chance, Stillstand verliert das schnell.

### Knoten (Alpha, umgesetzt)
| Ast | Stufe | Knoten | Ränge | Je Rang |
|---|---|---|---|---|
| Sturmläufer | Stufe 1 | Leichtfuß | 5 | Rückenwind baut sich 10 % schneller auf |
| Sturmläufer | Stufe 1 | Sturmschleppe | 5 | Windschleppe +8 % Schaden, +5 % Breite |
| Sturmläufer | Stufe 2 (ab 15) | Sturmlauf | 3 | Rückenwind +3 % Tempo-Maximum |
| Sturmläufer | Stufe 2 (ab 15) | Wirbelsturm | 2 | Zyklon +1 Tornado, +10 % Dauer |
| Sturmläufer | Stufe 3 (ab 45) | Böenläufer | 3 | Böenschild +8 % Ausweichchance |
| Sturmläufer | **Schlussstein (ab 90)** | **Ewiger Wind** | 1 | Rückenwind verfällt erst nach 2 s Stillstand, baut sich aber 30 % langsamer auf. |
| Jäger | Stufe 1 | Scharfes Auge | 5 | +1 % Krit-Chance |
| Jäger | Stufe 1 | Falkenblick | 5 | Falkenauge +5 % Schaden, +1 Pfeil je 2 Ränge |
| Jäger | Stufe 2 (ab 15) | Klingenschärfe | 3 | Krit-Schaden +15 % |
| Jäger | Stufe 2 (ab 15) | Henker | 3 | Scherenschnitt +1 Sprung, +10 % Schaden |
| Jäger | Stufe 3 (ab 45) | Großwild | 3 | +8 % Schaden gegen Champions und Bosse |
| Jäger | **Schlussstein (ab 90)** | **Todesmal** | 1 | Krits markieren Champions und Bosse 5 s lang: Sie erleiden +25 % Schaden von allen Spielern. |
| Klingentanz | Stufe 1 | Windpfeil | 5 | Windpfeil +6 % Schaden |
| Klingentanz | Stufe 1 | Klingenwind | 5 | Klingenwind +8 % Schaden |
| Klingentanz | Stufe 2 (ab 15) | Pfeilfächer | 2 | Windpfeil +1 Pfeil |
| Klingentanz | Stufe 2 (ab 15) | Klingenkranz | 3 | Klingenwind +1 Klinge |
| Klingentanz | Stufe 3 (ab 45) | Durchschlag | 2 | Alle Fähigkeiten +1 Durchschlag |
| Klingentanz | **Schlussstein (ab 90)** | **Sturmschneide** | 1 | Jeder Krit springt mit 25 % Chance auf einen weiteren Gegner in der Nähe über (60 % Schaden). |

### Builds
**Wirbelsturm-Läufer** (Ast Sturmläufer)
- **Fähigkeiten:** Windschleppe → Wirbelspur, Zyklon → Windhosen, Böenschild → Sturmauge, Windpfeil
- **Gegenstände:** Set der offenen Winde (Windstoß als Sprint), Sturmschärpe, 2× Ring der Böen. Ausdauer verlängert die Spur.
- **Spielweise:** Niemals anhalten. Große Kreise um die Gegner laufen, die Spur tötet.

**Champion-Jäger** (Ast Jäger)
- **Fähigkeiten:** Falkenauge → Adlerblick, Scherenschnitt → Henker, Windpfeil → Sturmpfeil
- **Gegenstände:** Blutstein-Anhänger, Siegelring, Wind-Teile für Beweglichkeit (Krit)
- **Spielweise:** Champions und Boss in Sekunden ausschalten. Wichtig, seit spät jeder vierte Gegner ein Champion ist. Im Koop markiert er Ziele für alle.

**Klingensturm** (Ast Klingentanz)
- **Fähigkeiten:** Klingenwind → Klingenkranz, Windpfeil → Pfeilfächer, Böenschild → Windmantel
- **Gegenstände:** Ring der Böen, Sturmauge, Händler-Set (Beweglichkeit/Konstitution; mehr Gold für Neu-Würfeln)
- **Spielweise:** Den Bildschirm mit Klingen füllen. Mit Sturmschneide springen Krits auf weitere Gegner über.

---

## 7. Morvaine – Seelen (Tod, magisch, Intelligenz)

Sein Kern: Seelen sammeln sich bis zu einer Schwelle und entladen sich dann als Seelensturm.

### Knoten (Alpha, umgesetzt)
| Ast | Stufe | Knoten | Ränge | Je Rang |
|---|---|---|---|---|
| Totenheer | Stufe 1 | Reiche Ernte | 5 | Seelenernte +8 % Chance |
| Totenheer | Stufe 1 | Knochenmark | 5 | Diener +8 % Schaden, +5 % Dauer |
| Totenheer | Stufe 2 (ab 15) | Heerschau | 2 | Seelenernte +1 Diener |
| Totenheer | Stufe 2 (ab 15) | Grabesfrost | 3 | Grabeskälte +10 % Fläche, +10 % Schaden |
| Totenheer | Stufe 3 (ab 45) | Seelenhunger | 3 | Normale Gegner geben 5 % öfter Seelen |
| Totenheer | **Schlussstein (ab 90)** | **Heerführer** | 1 | Diener +60 % Schaden und +2 Diener. Der Seelensturm verursacht 50 % weniger Schaden. |
| Seelenschnitter | Stufe 1 | Seelenglut | 5 | Seelenfunke +6 % Schaden |
| Seelenschnitter | Stufe 1 | Totenglocke | 5 | Hinrichtungsschwelle +5 % |
| Seelenschnitter | Stufe 2 (ab 15) | Funkenflug | 2 | Seelenfunke +1 Funke |
| Seelenschnitter | Stufe 2 (ab 15) | Sturmgewalt | 3 | Seelensturm +15 % Schaden |
| Seelenschnitter | **Schlussstein (ab 90)** | **Ewige Ernte** | 1 | Der Seelensturm entlädt sich schon bei halber Schwelle – mit halber Stärke, dafür doppelt so oft. |
| Blutmagie | Stufe 1 | Blutdurst | 5 | Blutpakt +10 % Lebensraub |
| Blutmagie | Stufe 1 | Lebenskraft | 5 | +1 Konstitution zu Rundenbeginn |
| Blutmagie | Stufe 2 (ab 15) | Pfählung | 2 | Knochenspeer +1 Speer, +10 % Schaden |
| Blutmagie | Stufe 2 (ab 15) | Blutnova | 3 | Blutpakt +10 % Schaden, +8 % Fläche |
| Blutmagie | **Schlussstein (ab 90)** | **Untot** | 1 | Ein tödlicher Treffer lässt Morvaine mit 1 Leben stehen und löst sofort einen Seelensturm aus (alle 90 s). |

### Builds
**Nekromant** (Ast Totenheer)
- **Fähigkeiten:** Seelenernte → Knochenheer, Seelenfunke → Irrlichter (Kills bringen Seelen), Grabeskälte → Ewiger Winter (Gegner bleiben bei den Dienern)
- **Gegenstände:** Asche-Set (Totenruf: noch mehr Geister), Knochenring, Sturmauge
- **Spielweise:** Morvaine bleibt hinten, die Armee kämpft. Seelen machen die Armee mit jeder Minute stärker.

**Henker** (Ast Seelenschnitter)
- **Fähigkeiten:** Totenglocke → Seelenzoll, Grabeskälte → Totenfrost (drückt Leben unter die Schwelle), Namenlose Steine → Verfluchte Erde
- **Gegenstände:** Bernsteinamulett, Knochenring, Ring der Böen (Glocke öfter läuten)
- **Spielweise:** Gegner anschlagen statt töten und dann mit der Glocke ernten. Jede Hinrichtung füllt die Seelen.

**Blutfürst** (Ast Blutmagie)
- **Fähigkeiten:** Blutpakt → Hohepriester, Knochenspeer → Pfähler, Grabeskälte
- **Gegenstände:** Kharad-Set (Konstitution = größeres Opfer = größere Nova), Kettengürtel der Wacht
- **Spielweise:** Absichtlich mit wenig Leben spielen, Lebensraub hält ihn oben. Untot fängt den einen Fehler ab.

---

## 8. Gegenstände: Beobachtungen für die Balance

- **Königliches Erbe gibt Stärke,** passt also zu Rusk und Vehyr. Thematisch ist es aber das Feuer-Set. Wenn Esmeralda es tragen soll, wäre Intelligenz als Haupt- und Stärke als Nebenattribut besser.
- **Willenskraft** ist für Flächen-Builds (Esmeralda Kettenbrand, Thalira Mahlstrom) der wichtigste Wert, und dafür gibt es bisher nur das Sturmauge und das Spiegelsee-Set. Ein Willenskraft-Ring würde helfen.
- **Anti-Synergien sind gewollt:** Kharad (Erdspalte stößt weg) gegen Rusks Ruf der Tiefe (zieht heran). Daran merkt man, dass Entscheidungen zählen.
- **Später (Baustelle):** Zufällige Zusatzwerte auf Gegenständen würden genau diese Builds feiner abstimmbar machen. Dann bekommt auch der Verzauberer seinen Sinn.

---

## 9. Stand der Umsetzung

**Umgesetzt (Alpha):**
- `SkillTreeCatalog`: alle Knoten als Tabelle, `SkillTreeRules`: Stufen, Kosten, ein Schlussstein.
- `SkillTreeBonuses`: rechnet die Ränge zu Rundenbeginn zusammen. Fähigkeitswerte laufen über `Ability.S`, Merkmale lesen `t:`-Werte.
- Alle 15 Schlusssteine sind eingebaut (Merkmale, `SkillTreeHooks`, Player, Feuerball).
- `MemoryTracker`: Vergabe während der Runde, Anzeige auf dem End-Bildschirm.
- Speicherung in `SaveSystem` (`memories`, `skillTrees`), Menü `SkillTreeMenu` aus der Sammlung.

**Noch offen / Ideen für später:**
- Balance nach den ersten Testrunden (vor allem Lauffeuer-Ketten, Berg, Ewige Ernte).
- Einzelne Ränge zurücknehmen statt nur den ganzen Baum.
- Eigene Icons für Knoten und eine echte Baum-Grafik mit Verbindungslinien.
- Schlusssteine aus dem ersten Konzept, die mehr Aufwand brauchen (Heerführer mit Todesrittern, Lawinenkönig mit Geröllspur, Kristallherz mit Nova).