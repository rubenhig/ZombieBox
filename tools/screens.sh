#!/usr/bin/env bash
# Guarda una imagen de cada pantalla y el audio (audio.wav), jugando una partida corta con tres bots (~30 s).
# Uso: tools/screens.sh [carpeta]   (NO_BUILD=1 si ya está compilado)
# Funciona también con el monitor apagado (scripts/Core/Offscreen.cs).
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="${1:-$(mktemp -d)}"; port="${PORT:-7795}"
mkdir -p "$out"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
trap 'kill $(jobs -p) 2>/dev/null || true' EXIT
"$GODOT" --headless --path . -- --server --mode deathmatch --port "$port" --min-players 4 --match-seconds 25 >/dev/null 2>&1 &
sleep 1.5
"$GODOT" --audio-driver Dummy --path . --windowed --resolution 1280x720 -- --probe screens --bot --port "$port" --playtest-dir "$out" >"$out/log.txt" 2>&1 &
game=$!
sleep 6
for _ in 1 2 3; do "$GODOT" --headless --path . -- --connect 127.0.0.1 --port "$port" --bot >/dev/null 2>&1 & done
wait "$game" || { tail -20 "$out/log.txt"; exit 1; }
ls "$out"/*.png
