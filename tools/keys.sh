#!/usr/bin/env bash
# Cambia las teclas desde Ajustes, con ratón y teclado simulados, y juega con ellas (~15 s). Guarda imágenes.
# Uso: tools/keys.sh [carpeta]   (NO_BUILD=1 si ya está compilado)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="${1:-$(mktemp -d)}"; port="${PORT:-7796}"
mkdir -p "$out"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
trap 'kill $(jobs -p) 2>/dev/null || true' EXIT
"$GODOT" --headless --path . -- --server --mode deathmatch --map patio --sandbox --gadgets 15 --bots 1 --min-players 1 --port "$port" >"$out/server.txt" 2>&1 &
sleep 1.5
code=0
"$GODOT" --audio-driver Dummy --path . --windowed --resolution 1280x720 ${EXTRA:-} -- --connect 127.0.0.1 --port "$port" --probe keys --playtest-dir "$out" >"$out/log.txt" 2>&1 || code=$?
grep -E '^PROBE|ERROR|Exception' "$out/log.txt" || true
ls "$out"/*.png 2>/dev/null || true
exit $code
