#!/usr/bin/env bash
# Imágenes a 1920x1080 de lo más alocado de Zombies en 3D: el muñeco, el lanzagranadas y una cadena de bidones (~1 min).
# Uso: tools/wild3d.sh [carpeta]   (NO_BUILD=1 si ya está compilado; MAP=patio cambia el mapa)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="${1:-$(mktemp -d)}"; mkdir -p "$out"; out="$(cd "$out" && pwd)"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
code=0
timeout 400 "$GODOT" --audio-driver Dummy --path . --windowed --resolution 1920x1080 -- --single-player --mode zombies ${MAP:+--map "$MAP"} --bots 0 --probe wild3d --view3d --playtest-dir "$out" >"$out/log.txt" 2>&1 || code=$?
grep -E 'PROBE|WILD|OFFSCREEN|ERROR|Exception' "$out/log.txt" | sort | uniq -c | head -20 || true
echo "$out"
exit $code
