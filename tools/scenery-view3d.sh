#!/usr/bin/env bash
# Fotos fijas de los decorados 3D, sin partida, en una pantalla virtual y sin tarjeta gráfica (~1 min).
# Uso: tools/scenery-view3d.sh carpeta [mapas...]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
mkdir -p "$1"; out="$(cd "$1" && pwd)"; shift
[ $# -gt 0 ] || set -- market warehouse offices patio corridors crossing street station laboratory
__GLX_VENDOR_LIBRARY_NAME=mesa LIBGL_ALWAYS_SOFTWARE=1 timeout 170 xvfb-run -a -s "-screen 0 1920x1080x24" \
  "$GODOT" --audio-driver Dummy --path . --windowed --resolution 1920x1080 res://scenes/SceneryShots.tscn -- "$out" "$@" 2>&1 | tee "$out/log.txt" | grep -E "SCENERY|ERROR|SHADER|Exception|   at" | sort | uniq -c | head -30
