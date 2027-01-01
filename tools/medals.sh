#!/usr/bin/env bash
# Cuántas medallas de cada clase salen en partidas de bots, para ver cuáles sobran o no salen nunca (~1 min).
# Uso: tools/medals.sh [segundos] [carpeta para guardar imágenes]   (NO_BUILD=1 si ya está compilado)
# Con otra sesión en pantalla la ventana puede fallar: entonces, xvfb-run -a -s "-screen 0 1920x1080x24" tools/medals.sh …
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
[ -d .godot/imported ] || "$GODOT" --headless --path . --import
seconds="${1:-50}"; shots="${2:-}"; port="${PORT:-7960}"; logs="$(mktemp -d)"; pids=(); i=0
trap 'kill "${pids[@]}" 2>/dev/null || true; rm -rf "$logs"' EXIT
modes=(deathmatch teams capture-flag domination); maps=(warehouse patio crossing corridors)
for mode in "${modes[@]}"; do
  "$GODOT" --headless --path . -- --server --mode "$mode" --map "${maps[$i]}" --bots 8 --min-players 2 --kill-limit 500 --match-seconds "$seconds" --port "$((port + i))" >"$logs/$mode" 2>&1 & pids+=($!)
  i=$((i + 1))
done
sleep 2; i=0; clients=()
for mode in "${modes[@]}"; do
  screen=(--headless); save=()
  [ -z "$shots" ] || [ "$mode" != teams ] || { mkdir -p "$shots"; screen=(--windowed --resolution 1280x720 --audio-driver Dummy); save=(--playtest-dir "$shots"); }
  "$GODOT" "${screen[@]}" --path . -- --probe medals --connect 127.0.0.1 --bot --match-seconds "$seconds" --port "$((port + i))" "${save[@]}" >"$logs/$mode-client" 2>&1 & pids+=($!); clients+=($!)
  i=$((i + 1))
done
failed=0
for c in "${clients[@]}"; do wait "$c" || failed=1; done
for mode in "${modes[@]}"; do
  echo "== $mode"
  grep -hoE 'Medals\. .*|Match over.*' "$logs/$mode" | cut -c1-400 || failed=1
  grep -hE '^(RESULT|PROBE.*FAIL)' "$logs/$mode-client" || true
  grep -hnE '^(ERROR|SCRIPT ERROR|FATAL)|Unhandled|Exception' -A4 "$logs/$mode" "$logs/$mode-client" | grep -v fontconfig | cut -c1-200 | head -6 || true
done
exit $failed
