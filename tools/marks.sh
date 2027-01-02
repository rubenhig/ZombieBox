#!/usr/bin/env bash
# Prueba la tecla de marcar contra bots en Dominio y guarda imágenes de las marcas y la rueda (~30 s).
# Uso: tools/marks.sh [carpeta]   (NO_BUILD=1 si ya está compilado; HEADLESS=1 sin ventana ni imágenes)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="${1:-$(mktemp -d)}"; port="${PORT:-7798}"
mkdir -p "$out"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
trap 'kill $(jobs -p) 2>/dev/null || true' EXIT
"$GODOT" --headless --path . -- --server --mode domination --map "${MAP:-warehouse}" --bots 6 --min-players 1 --port "$port" >"$out/server.txt" 2>&1 &
sleep 1.5
window=(--audio-driver Dummy --windowed --resolution 1280x720); [ -z "${HEADLESS:-}" ] || window=(--headless)
code=0
"$GODOT" "${window[@]}" --path . -- --connect 127.0.0.1 --port "$port" --probe screens-marks --playtest-dir "$out" >"$out/log.txt" 2>&1 || code=$?
grep -E '^PROBE|ERROR|Exception' "$out/log.txt" || true
ls "$out"/*.png 2>/dev/null || true
exit $code
