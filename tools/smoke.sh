#!/usr/bin/env bash
# Guarda imágenes del humo (apuntar, en el aire, desde fuera y desde dentro) y del aviso de teclas (~20 s).
# Uso: tools/smoke.sh [carpeta]   (NO_BUILD=1 si ya está compilado; MAP=patio cambia el mapa; PROBE=screens-flash, la cegadora)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="${1:-$(mktemp -d)}"; port="${PORT:-7797}"
mkdir -p "$out"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
trap 'kill $(jobs -p) 2>/dev/null || true' EXIT
"$GODOT" --headless --path . -- --server --mode deathmatch --map "${MAP:-warehouse}" --sandbox --gadgets 15 --bots 5 --bot-push --min-players 1 --port "$port" >"$out/server.txt" 2>&1 &
sleep 1.5
code=0
"$GODOT" --audio-driver Dummy --path . --windowed --resolution 1280x720 -- --probe "${PROBE:-screens-smoke}" --port "$port" --playtest-dir "$out" >"$out/log.txt" 2>&1 || code=$?
grep -E '^PROBE|ERROR|Exception' "$out/log.txt" || true
ls "$out"/*.png
exit $code
