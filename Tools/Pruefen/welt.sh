#!/bin/bash
# Prüft das Gelände im Hauptspiel, ohne echte Spielstände anzufassen (eigenes APPDATA im Temp-Ordner).
#   Tools/Pruefen/welt.sh <Name> <Generation> <Seed> [Optionen aus Docs/Gelaende.md, Abschnitt Prüfen]
#   Tools/Pruefen/welt.sh a 4 7 --places --only=Uferhort        misst Dörfer, Gräber und Horte
#   Tools/Pruefen/welt.sh b 3 21 --shots                        Bilder nach <Temp>/survivor-pruefung/b/shots
# GODOT = Pfad zur ..._mono_win64_console.exe. Höchstens etwa vier Läufe zugleich, jeder mit eigenem Namen.
: "${GODOT:?Bitte GODOT auf die Godot-Konsole (mono, 4.8) setzen}"
[ $# -ge 3 ] || { sed -n 2,6p "$0"; exit 1; }
cd "$(dirname "$0")/../.." || exit 1
name=$1; gen=$2; seed=$3; shift 3
d="${TEMP:-/tmp}/survivor-pruefung/$name"; mkdir -p "$d/shots"; d="$(cd "$d" && pwd -W 2>/dev/null || pwd)"
args=(); for a in "$@"; do [ "$a" = --shots ] && a="--shots=$d/shots"; args+=("$a"); done
APPDATA="$(cygpath -w "$d")" timeout 300 "$GODOT" --path . res://Scenes/World/GameWorld.tscn -- --terrain-check --gen=$gen --seed=$seed "${args[@]}" > "$d/run.log" 2>&1
echo "== $name beendet mit $? · Protokoll: $d/run.log"
grep -E 'ERROR|FEHLER|falsch=[1-9]|^BLOCK' "$d/run.log" | sort | uniq -c | head -20
grep -E '^(HORTE|DOERFER|GRAEBER|WEGE|SCHMIEDEN|ZUGANG|ZEIT)' "$d/run.log"
