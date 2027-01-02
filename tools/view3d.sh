#!/usr/bin/env bash
# Imágenes y vídeo de la vista 3D, jugando contra bots sin abrir nada en pantalla.
# Uso: tools/view3d.sh carpeta [modo] [mapa] [segundos] [bots]
#   ENGINE_ARGS="--rendering-method forward_plus" prueba otro motor
#   PICTURES=5 imagen cada 5 s (0: mide los fps)  VIDEO=demo.mp4 graba   SERVER_ARGS, CLIENT_ARGS="--view2d"   NO_BUILD=1
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="$1"; mode="${2:-deathmatch}"; map="${3:-warehouse}"; seconds="${4:-20}"; bots="${5:-8}"; port="${PORT:-7810}"
mkdir -p "$out"; out="$(cd "$out" && pwd)"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
trap 'kill $(jobs -p) 2>/dev/null; wait' EXIT
"$GODOT" --headless --path . -- --server --port "$port" --mode "$mode" --map "$map" --bots "$bots" --min-players 1 --match-seconds 600 ${SERVER_ARGS:-} >"$out/server.txt" 2>&1 &
sleep 1.5
timeout $((seconds + 60)) "$GODOT" --audio-driver Dummy --path . --windowed --resolution 1920x1080 ${ENGINE_ARGS:-} -- --probe film --connect 127.0.0.1 --port "$port" --bot \
  --seconds "$seconds" --picture-every "${PICTURES:-5}" ${VIDEO:+--video "$out/$VIDEO"} --playtest-dir "$out" ${CLIENT_ARGS:-} >"$out/log.txt" 2>&1 || true
grep -E "FILM|OFFSCREEN|PROBE|ERROR|Exception|   at" "$out/log.txt" | sort | uniq -c | head -40
