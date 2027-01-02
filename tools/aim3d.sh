#!/usr/bin/env bash
# Apuntar en 3D, yo solo contra bots quietos (~1 min): cuánto se separa la guía del cursor mientras la cámara se adelanta,
# aciertos del rifle con el ratón en la cabeza, el pecho y los pies en 16 direcciones, antes y ahora, e imágenes.
# Uso: tools/aim3d.sh [carpeta]   (NO_BUILD=1 si ya está compilado; MAP=patio cambia el mapa; ONLY_PICTURES=1, solo las imágenes)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="${1:-$(mktemp -d)}"; mkdir -p "$out"; out="$(cd "$out" && pwd)"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
code=0
timeout 600 "$GODOT" --audio-driver Dummy --path . --windowed --resolution 1920x1080 --fixed-fps 60 -- --single-player --mode deathmatch --map "${MAP:-warehouse}" --bots 3 --kill-limit 1000000 --match-seconds 1000000 --probe aim3d --view3d ${ONLY_PICTURES:+--rounds 0} --playtest-dir "$out" >"$out/log.txt" 2>&1 || code=$?
grep -E '^AIM|^PROBE|ERROR|Exception' "$out/log.txt" | head -60 || true
ls "$out"/*.png 2>/dev/null || true
exit $code
