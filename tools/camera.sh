#!/usr/bin/env bash
# La rueda, el zoom y las tres cámaras, con ratón y teclado simulados (~60 s). Guarda imágenes y vídeos.
# Uso: tools/camera.sh [carpeta] [mapa]   (NO_BUILD=1 si ya está compilado)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="${1:-$(mktemp -d)}"; port="${PORT:-7797}"
mkdir -p "$out"; out="$(cd "$out" && pwd)"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
trap 'kill $(jobs -p) 2>/dev/null || true' EXIT
"$GODOT" --headless --path . -- --server --mode deathmatch --map "${2:-street}" --sandbox --gadgets 15 --bots 3 --min-players 1 --port "$port" >"$out/server.txt" 2>&1 &
sleep 1.5
code=0
timeout 400 "$GODOT" --audio-driver Dummy --path . --windowed --resolution 1920x1080 ${EXTRA:-} -- --connect 127.0.0.1 --port "$port" --main rifle --probe camera --playtest-dir "$out" >"$out/log.txt" 2>&1 || code=$?
grep -E '^PROBE|^OFFSCREEN|ERROR|Exception' "$out/log.txt" || true
ls "$out"/*.png "$out"/*.mp4 2>/dev/null || true
exit $code
