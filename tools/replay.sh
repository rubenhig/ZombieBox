#!/usr/bin/env bash
# Imágenes de la repetición de cómo te eliminan, por rondas contra bots (~60 s).
# Uso: tools/replay.sh carpeta [mapa] [segundos] [bots]   (NO_BUILD=1 si ya está compilado)
# MODE=teams no espera a caer: enseña tres repeticiones montadas, y los nombres entre una y otra.
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="$1"; map="${2:-warehouse}"; seconds="${3:-60}"; bots="${4:-7}"; port="${PORT:-7811}"
mkdir -p "$out"; out="$(cd "$out" && pwd)"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
trap 'kill $(jobs -p) 2>/dev/null; wait' EXIT
"$GODOT" --headless --path . -- --server --port "$port" --mode "${MODE:-last-standing}" --map "$map" --bots "$bots" --min-players 1 --round-seconds 40 ${SERVER_ARGS:-} >"$out/server.txt" 2>&1 &
sleep 1.5
timeout $((seconds + 40)) "$GODOT" --audio-driver Dummy --path . --windowed --resolution 1920x1080 -- --probe replay --connect 127.0.0.1 --port "$port" --bot --bot-peaceful \
  --seconds "$seconds" --playtest-dir "$out" --view3d ${CLIENT_ARGS:-} >"$out/log.txt" 2>&1 || true
grep -E "REPLAY|OFFSCREEN|PROBE|ERROR|Exception|   at" "$out/log.txt" | sort | uniq -c | head -40
