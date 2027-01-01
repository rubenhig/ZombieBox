#!/usr/bin/env bash
# Capturar la bandera, Dominio y Baja confirmada a la vez: bots del servidor y un cliente con mala red
# (~1 min). Comprueba que se puntúa y que no llega ningún rival oculto.
# Uso: tools/objectives.sh [carpeta para guardar imágenes]   (NO_BUILD=1 si ya está compilado)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
[ -d .godot/imported ] || "$GODOT" --headless --path . --import
port="${PORT:-7820}"; shots="${1:-}"; logs="$(mktemp -d)"; pids=()
trap 'kill "${pids[@]}" 2>/dev/null || true; rm -rf "$logs"' EXIT
net=(--sim-rtt 100 --sim-jitter 5 --sim-loss 0.02)
screen=(--headless); [ -z "$shots" ] || { mkdir -p "$shots"; screen=(--windowed --resolution 1280x720 --audio-driver Dummy); }
maps=(crossing corridors warehouse); bots=(4 8 8); length=(65 45 45); i=0
for mode in capture-flag domination kill-confirmed; do
  "$GODOT" --headless --path . -- --probe obj-server --server --mode "$mode" --map "${maps[$i]}" --bots "${bots[$i]}" --min-players 2 --match-seconds "${length[$i]}" --port "$((port + i))" "${net[@]}" >"$logs/$mode-server" 2>&1 & pids+=($!)
  i=$((i + 1))
done
sleep 2; i=0
for mode in capture-flag domination kill-confirmed; do
  # En una, el cliente dice tarde qué lleva, para probar que no recupera lo gastado.
  late=(); [ "$mode" != kill-confirmed ] || late=(--late-choices)
  "$GODOT" "${screen[@]}" --path . -- --probe obj-client "${late[@]}" --connect 127.0.0.1 --bot --match-seconds "${length[$i]}" --port "$((port + i))" ${shots:+--playtest-dir "$shots"} "${net[@]}" >"$logs/$mode-client" 2>&1 & pids+=($!)
  i=$((i + 1))
done
failed=0
for p in "${pids[@]}"; do wait "$p" || failed=1; done
for f in "$logs"/*; do
  grep -hE '^RESULT' "$f" | sed "s/^/$(basename "$f") /" || true
  if grep -hE '^PROBE.*FAIL' "$f"; then failed=1; echo "--- final de $(basename "$f")"; tail -15 "$f" | cut -c1-200; fi
  if sed '/^PROBE .*: OK/q' "$f" | grep -nE '^(ERROR|SCRIPT ERROR|FATAL)|Unhandled|Exception' -A6 | grep -vE 'Unable to load fontconfig|Unable to send packet on channel 0' | cut -c1-200 | head -8 | grep .; then failed=1; fi
done
[ $failed = 0 ] && echo "OBJETIVOS: correcto" || { echo "OBJETIVOS: con fallos"; exit 1; }
