# Gebirge: Technik, Entscheidungen, Stand

Übergabe-Dokument für die Geländemechanik (Berge als Kulisse mit Pässen). Die Regeln, *wo* was entsteht,
stehen in [Generierungsregeln.md](Generierungsregeln.md); offene Aufgaben in [TODO.md](TODO.md)
(Milestone „Welt im Stilprobe-Stil“).

**Stand:** Eigenständige Stilprobe, noch nicht im Hauptspiel. Das Hauptspiel nutzt weiter `CliffMap`/`WaterMap`.

## Dateien

| Datei | Inhalt |
|---|---|
| `Scenes/Probe/MountainProbe.tscn` | Probe-Szene (im Editor starten) |
| `Scripts/World/Mountains/MountainProbe.cs` | Alles in einer Datei: Plan, Höhenkarte, Kollision, Wegsuche, Bewuchs, Kamera, Testmodus |
| `Shaders/MountainCommon.gdshaderinc` | Projektion, Raymarch, Sichtbereich (von beiden Shadern genutzt) |
| `Shaders/MountainTerrain.gdshader` | Boden und Berge: Licht, Schatten, Höhenstufen, Wasser, Schnitt im Sichtbereich |
| `Shaders/MountainSprite.gdshader` | Figuren und Objekte: Verdeckung durch Gelände, Silhouette der Figur |

## Aufbau

**Welt:**
- 6144 × 6144 px; Höhenkarte mit 768 × 768 Zellen (8 px je Zelle).
- Die Karte geht als Textur `mt_height` (RGBA-Float) an die Shader:
  - R = Höhe (px)
  - G = Pfad
  - B = Wasser
  - A = Kälte (um wie viel Baum- und Schneegrenze tiefer liegen)

**Ablauf von `Generate(seed)`:**

1. **`Plan`**
   - Massiv mit 3 Eingängen am Rand.
   - Bereiche im Massiv (Schmiede plus Arena, Hochtal, Bergsee, gemischt) mit 900 px Mindestabstand.
   - Pässe als minimaler Spannbaum plus eine Abkürzung.
   - Bodenhöhen werden gesenkt, bis kein Pass steiler als `MaxRise` ist.
   - 2 Einzelberge im Tiefland.
   - Pässe per `RoutePass`: seitlich die tiefste Stelle suchen, glätten, Catmull-Rom-Kurve.
   - Danach Seen (`PlaceLake`) und Abflüsse (`AddOutflow`).
2. **`BuildField`:**
   - Grundgelände `RawHeight` (Massiv, Randgebirge, Einzelberge; Gipfelgruppen und Sättel per Rauschen).
   - Mit `min()` werden Bereiche (Blob-Umriss, flacher Boden) und Pässe (Korridor mit wechselnder Breite) hineingeschnitten.
   - Bäche graben ihr Bett.
   - Wasser, das auf einem Weg läge, wird zu 0 (Furt).
3. **`CheckReachable`:** Breitensuche mit genau der Begehbarkeit der Figur (`Walkable`). Ist ein Bereich nicht erreichbar oder sind es weniger als 3, wird der nächste Seed probiert (bis zu 12 Versuche).
4. **Feinschliff:**
   - `ComputeCold`: Höhenstufen, Nordhänge.
   - Textur erzeugen.
   - `FindVistas`: Aussichtspunkte, nur erreichbare.
   - `Populate`: Objekte setzen.

**Darstellung (Shader):**
- **Projektion:** Schräg von oben, `s = p + h·(0, −lift)`, Raymarch über die Höhenkarte (72 Schritte + 6 Verfeinerungen).
- **Licht** aus Westen, Schlagschatten, Umgebungsverdeckung, Wolkenschatten, Dunst nach Entfernung, Nebelbänke.
- **Farben:** Nur aus der Palette, in Stufen und ohne Verlauf.

**Sichtbereich um die Figur:**
- Ellipse mit Radius 150 px, höchstens 75 % durchsichtig, nach außen weich.
- Durchsichtig wird nur, was die Figur wirklich verdeckt: Gelände vor ihr und höher als sie, Objekte südlich von ihr.
- Hinter verdecktem Fels zeigt der Shader einen waagerechten Schnitt auf Figurenhöhe:
  - Berginneres als einfarbige Fläche mit dunkler Randlinie.
  - Die Linie liegt fest in der Welt und wandert nicht mit der Figur.

**Kollision:**
- **Begehbar** (`Walkable`): Steigung am Fuß und ±8 px in 4 Richtungen ≤ 0,9, und kein Wasser.
- **Gleiten** (`Move`): An Wänden wird der Anteil gegen die Wand entfernt (Normale aus dem Höhengradienten). Sonst werden gedrehte Richtungen probiert.
- **Teilschritte** von höchstens 4 px.

## Entscheidungen (mit Begründung)

| Entscheidung | Warum |
|---|---|
| Draufsicht schräg von oben, **keine Iso-Perspektive** | passt zu den vorhandenen Sprites und zum Rest des Spiels |
| `Persp = 0` (keine Parallaxe) | Mit Parallaxe rutschten hohe Wände schneller ins Bild als der Boden, das wirkte unruhig (Wunsch des Spielers) |
| **Absinken** hinter der Kamera und das alte **Ausblenden** um die Figur verworfen | „spannend, aber die normale Ansicht war zielführender“. Das Absinken bleibt per Taste T zum Vergleich erhalten, standardmäßig aus. |
| Sichtbereich mit **Schnitt auf Figurenhöhe** statt verzerrtem Gelände | Vorher verzog sich der Bereich unter der Figur, wenn man von der Rückseite auf einen Berg zulief. Gewünscht war ein fester Bergrand als Linie und das Innere als einfarbige Fläche. |
| Nur Verdecker werden durchsichtig, nie alles im Kreis | Sonst sähen Objekte rund um die Figur ausgeblendet „komisch“ aus |
| Berghöhen stark variierend (Gipfelgruppen, tiefe Sättel) | Eine gleichmäßige Mindesthöhe wirkte künstlich. Pässe laufen durch Senken und Sättel. |
| Zufällige Umrisse (Blob aus 5 Wellen, höchstens ±38 %) für Bereiche und Seen | natürlicher. Der See hat eine eigene Form. Die Arena bleibt eher rund (Monolithen-Ring). |
| Wege zuerst, die Natur weicht aus | Ein See quer über dem Weg sah falsch aus, siehe Generierungsregeln |
| Gleit-Kollision mit Fußbreite | Vorher blieb man am Hang hängen oder lief kurz auf den Hang |

## Testen

```
dotnet build
"C:\Program Files (x86)\Godot_v4.7.1-stable_mono_win64\Godot_v4.7.1-stable_mono_win64_console.exe" --path . Scenes/Probe/MountainProbe.tscn -- --shots=<Ordner>
```

**`--shots=<Ordner>`:**
- Läuft die Seeds in `ShotSeeds` (4242, 1337, 9001) ab: Übersicht, Einzelberg, Hang-Test, Aussichtspunkte, jeder Bereich.
- Speichert PNGs und schreibt nebenher Werte ins Log: FPS, steilster Stand, Hang-Test.
- Braucht ein Fenster, also nicht headless.

**`--headless … -- --check=100,200,300`:**
- Nur erzeugen und Regeln prüfen, ohne Bilder.
- Meldet Erreichbarkeit, See/Weg-Regel und Zahl der Abflüsse.

**`--nostreams`:** Schaltet die Bäche zum Vergleich ab.

**Im Spiel:**
- **WASD** laufen
- **R** neue Welt
- **T** Absinken
- **C** Sichtbereich

## Bekannte Schwächen / offen

- **Verworfene Seeds:** Viele Seeds werden verworfen (Erzeugen bis zu 14 s), siehe TODO.
- **Steile Wände:** Steile Nordwände wirken noch senkrecht gestreift.
- **Aussichtspunkte:** Es gibt nur wenige (0–2 je Welt).
- **Testbild Bergsee:** Der Testpunkt kann auf einem Pass unterhalb des Bodens liegen.
- **Bäche im Tiefland:** Sie versickern vorläufig. Später sollen sie in einen Fluss oder See münden.
- **Hochmoor:** Hat noch keinen eigenen Boden (nur Schilf und Büsche auf Wiese).
- **Einbau ins Hauptspiel (großer Schritt):**
  - ersetzt `CliffMap`
  - Gegner, Geschosse und Sortierung an der Höhenkarte
  - Platzierung von Dörfern, Gräbern, Horten und Schmieden
  - Sichtbereich auch für Bäume und Häuser, im Koop je Spieler
- **Weitere Geländeformen:** Tafelberge, Krater, Flusstäler, und die geplanten Regeln 4–7 (Wind, Übergänge, Geröll, Wege und Orte).
