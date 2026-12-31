#!/bin/bash
# Kartenprobe je Seed (Biomanteile, verbotene Nachbarn, Gebirge, Lava): Tools/Pruefen/karte.sh 7 21 99
: "${GODOT:?Bitte GODOT auf die Godot-Konsole (mono, 4.8) setzen}"
cd "$(dirname "$0")/../.." || exit 1
d="${TEMP:-/tmp}/survivor-pruefung/karte"; mkdir -p "$d"
export APPDATA="$(cygpath -w "$d")"
for s in "$@"; do timeout 200 "$GODOT" --headless --path . Scenes/Probe/MapProbe.tscn -- --check=$s > "$d/$s.txt" 2>&1 & done; wait
for s in "$@"; do grep -vE '^Godot|^$' "$d/$s.txt"; done
