#!/usr/bin/env bash
# Juega contra un bot con mala red simulada.
# Uso: play.sh [latencia ida y vuelta en ms] [segundos]     Por defecto: 100 ms, 120 s
set -euo pipefail
cd "$(dirname "$0")/../.."; rtt=${1:-100}; secs=${2:-120}; [ $# -gt 2 ] && shift 2 || set --
GODOT="${GODOT:-$(command -v godot || true)}"
for app in /Applications/Godot_mono.app "$HOME/Downloads/Godot_mono.app"; do
  [ -z "$GODOT" ] && [ -x "$app/Contents/MacOS/Godot" ] && GODOT="$app/Contents/MacOS/Godot"
done
[ -n "$GODOT" ] || { echo "No se encuentra Godot. Define GODOT=/ruta/a/godot"; exit 1; }
dotnet build --nologo -v quiet
sc=res://prototypes/netcode/NetSpike.tscn; net=(--rtt "$rtt" --jitter 5 --loss 0.02 --cap 18 --port 7850)
trap 'kill $(jobs -p) 2>/dev/null || true' EXIT
"$GODOT" --headless --path . $sc -- --role server --seconds $((secs+5)) "${net[@]}" >/dev/null 2>&1 &
sleep 1.5
"$GODOT" --headless --path . $sc -- --bot --seconds $((secs+3)) "${net[@]}" >/dev/null 2>&1 &
"$GODOT" --path . --windowed --resolution 1280x720 $sc -- --seconds "$secs" "${net[@]}" "$@" 2>&1 | grep -E 'RESULT client|ERROR' || true
