# Sound-Liste

Alle Klänge entstehen per Code. Soundeffekte erzeugt `Tools/gen_sfx.js` (→ `Assets/Audio/SFX/`), Musik erzeugt `Tools/gen_music.js` (→ `Assets/Audio/Music/`).

Priorität: **1** = gleich als Nächstes, **2** = bald, **3** = später/Feinschliff.
✅ = es gibt schon eine erste Fassung.

## Musik

| Stück | Wo | Stand |
|---|---|---|
| meadow | Wiese, Hochweide | ✅ |
| forest | Wald | ✅ |
| swamp | Sumpf, Nasswiese | ✅ |
| mountains | Berge | ✅ |
| desert | Wüste, Halbwüste | ✅ |
| ice | Eiswüste, Eisgebirge, gefrorenes Wasser, Frostküste, Gletscherufer, Kältesteppe | ✅ |
| volcano | Vulkan, Ascheebene, Vernarbte Hänge, Asche-Schneeflanke | ✅ |
| sea | Wasser, Insel | ✅ |
| dragon_graveyard | Drachenfriedhof | ✅ |
| hero_tomb | Grab der Helden | ✅ |
| boss_skarnyx | Kampf gegen die Gewitterschwinge, mit eigenem Teil für Phase 2 | 1 |
| village | Dörfer (Ruhezone), überblendet von der Biom-Musik | 2 |
| menu | Hauptmenü / Charakterauswahl | 2 |
| victory / game_over | kurze Jingles ohne Loop | 2 |

## Spieler

| Sound | Prio | Hinweis |
|---|---|---|
| Spieler wird getroffen | 1 | ✅ hit (eigene, dumpfere Variante für den Spieler) |
| Spieler stirbt | 1 | ✅ death |
| Wiederbelebung im Coop | 2 | aufsteigender Schimmer |
| Niedrige Lebenspunkte | 2 | leiser Herzschlag, keine Dauer-Sirene |
| Heiltrank trinken | 2 | Gluckern + heller Ton |
| Ausweichen / Sprint | 3 | ✅ dodge, dodge_fire, dodge_earth (+ _rise), dodge_water, dodge_wind, dodge_shadow – je Charakter eigenes Wischen |

## Aufsammeln & Fortschritt

| Sound | Prio | Hinweis |
|---|---|---|
| Erfahrung aufsammeln | 1 | ✅ pickup, sehr kurz und leise, Tonhöhe steigt bei schnellen Ketten |
| Gold | 1 | Münzklingeln |
| Material | 2 | je nach Biom: Stein, Kristall, Holz |
| Level-Up | 1 | ✅ levelup |
| Level-Up-Karte wählen | 1 | bestätigender Akkord |
| Item-Drop selten/legendär | 2 | Glitzern; legendär mit eigenem Jingle |
| Set-Bonus aktiviert | 3 | kurzer Akkord in der Elementfarbe |
| Erinnerungen erhalten | 3 | sanfter Glockenton |

## Fähigkeiten (je Element eine Klangfamilie)

| Sound | Prio | Hinweis |
|---|---|---|
| Feuer: Geschoss / Zone / Ring | 1 | ✅ fireball; Fauchen, Knistern |
| Wasser: Geschoss / Zone | 1 | Plätschern, Blubbern |
| Erde: Geschoss / Wand | 1 | Rumpeln, Steinschlag |
| Wind: Geschoss / Zone | 1 | Pfeifen, Böe |
| Tod: Geschoss / Seelen | 2 | hohl, hallend |
| Wand errichten | 2 | aufsteigendes Rumpeln |
| Diener / Köder beschwören | 2 | Puff + Glimmen |
| Fähigkeit nicht bereit | 3 | leises Klicken |

## Element-Reaktionen

Jede Reaktion bekommt einen eigenen, gut erkennbaren Klang. So lernt man die Kombinationen auch über das Ohr.

| Reaktion | Prio | Hinweis |
|---|---|---|
| Dampf | 2 | Zischen |
| Magma | 2 | Blubbern + Grollen |
| Flächenbrand | 2 | Fauchen, das sich ausbreitet |
| Schlamm | 2 | Schmatzen |
| Frost | 2 | Klirren |
| Sandsturm | 2 | Druckwelle + Rieseln |
| Verdammnis | 2 | tiefer Gong |

## Gegner

| Sound | Prio | Hinweis |
|---|---|---|
| Gegner getroffen | 1 | ✅ hit; mehrere leicht verschiedene Varianten, gedrosselt bei vielen Treffern |
| Gegner stirbt | 1 | kurzer Puff, mehrere Varianten |
| Champion erscheint | 2 | tiefer Akzent |
| Champion stirbt | 2 | größerer Knall |
| Einkesselung beginnt | 1 | subtiles Warnsignal (Trommelwirbel aus der Ferne) |
| Gegnertyp-Laute (Frost, Feuer, Wüste, Sumpf) | 3 | gelegentlich, nicht bei jedem Gegner |

## Boss: Skarnyx, die Gewitterschwinge

Ihre Angriffe sollen am Klang erkennbar sein, ohne zu laut zu warnen.

| Sound | Prio | Hinweis |
|---|---|---|
| Ankunft | 1 | ✅ thunder + Kreischen |
| Sturzflug | 1 | anschwellendes Pfeifen, solange der Schatten wächst |
| Flügelschlag-Böe | 1 | tiefes Wusch |
| Kreischen (Betäubung) | 1 | schrill, kurzes Ausholen davor |
| Krallengriff | 2 | Packen + Flügelschlagen |
| Blitzkamm (Phase 2) | 1 | Knistern als Aufladung, dann Blitzschlag |
| Phase-2-Wechsel | 1 | Donner + Musikwechsel |
| Landung (verwundbar) | 1 | schwerer Aufprall |
| Besiegt | 1 | langer Schrei, Donner verhallt |

## Welt & Orte

| Sound | Prio | Hinweis |
|---|---|---|
| Ort entdeckt (Banner) | 1 | kurzer Fanfaren-Jingle |
| Dorf betreten | 2 | Glocke + Musik blendet über |
| Händler: kaufen / verkaufen | 2 | Münzen |
| Schmied | 2 | Hammer auf Amboss |
| Verzauberer | 3 | Schimmern |
| Glücksspiel | 3 | Würfel / Rad |
| Legendäre Schmiede | 2 | tiefes Glühen, Funken |
| Versteck öffnen | 2 | Truhe knarzt + Glitzern |
| Turm aktiviert (Karte deckt auf) | 2 | aufsteigende Töne |
| Grab der Helden / Obelisk | 2 | Hall, Chor-artiger Ton |

## Benutzeroberfläche

| Sound | Prio | Hinweis |
|---|---|---|
| Menü: Auswahl bewegen | 1 | sehr kurzer Tick |
| Bestätigen | 1 | heller Doppelton |
| Zurück / Abbrechen | 1 | tieferer Doppelton |
| Tab wechseln (LB/RB) | 2 | Wisch |
| Ausrüsten / Ablegen | 2 | Stoff- bzw. Metallklang je nach Slot |
| Nicht möglich (z. B. zu wenig Gold) | 2 | dumpfes Brummen |
| Pause öffnen / schließen | 3 | Musik leiser statt eigenem Sound |

## Technische Hinweise

- Häufige Sounds (Treffer, Erfahrung) brauchen 3–5 Varianten und eine Obergrenze, wie viele gleichzeitig spielen dürfen. Sonst wird es bei 300 Gegnern zu Lärm.
- Alles läuft über den Bus SFX bzw. Music, damit die Lautstärkeregler im Optionsmenü greifen.
- Die Musik wechselt mit Überblendung (Scripts/Core/MusicManager.cs). Das Biom wird an der Gruppenmitte gemessen (Scripts/World/BiomeMusic.cs).
