#!/usr/bin/env bash
# Deathmatch entero con 8 clientes, 100 ms y 2 % de pérdida. Falla si hay errores, si alguien
# ve otro marcador o recibe lo que no debe. Muestra ancho de banda y tiempo del servidor.
# RTT, JITTER y LOSS cambian la red simulada.
# Uso: tools/match8.sh [segundos de partida, 300 por defecto] [bajas para ganar, 15 por defecto]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
seconds="${1:-300}"; kills="${2:-15}"; port="${PORT:-7760}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
[ -d .godot/imported ] || "$GODOT" --headless --path . --import
logs="$(mktemp -d)"
trap 'kill $(jobs -p) 2>/dev/null || true; rm -rf "$logs"' EXIT
args=(--port "$port" --match-seconds "$seconds" --sim-rtt "${RTT:-100}" --sim-jitter "${JITTER:-5}" --sim-loss "${LOSS:-0.02}")
run() { "$GODOT" --headless --path . -- --probe "$1" "${@:2}" "${args[@]}" >"$logs/$1" 2>&1 & pids+=($!); }
pids=(); names=(dm-server dm-asks dm-1 dm-2 dm-3 dm-4 dm-5 dm-6 dm-7)
run dm-server --server --mode deathmatch --min-players 8 --kill-limit "$kills" --tuning --playtest-dir "$logs"
sleep 2
for c in "${names[@]:1}"; do run "$c" --connect 127.0.0.1 --bot; done
failed=0
for i in "${!pids[@]}"; do
  n="${names[$i]}"
  wait "${pids[$i]}" || failed=1
  grep -E "^PROBE $n: (OK|FAIL)" "$logs/$n" || failed=1
  if sed "/^PROBE $n: OK/q" "$logs/$n" | grep -E '^(ERROR|SCRIPT ERROR|FATAL)|Unhandled|Exception' | grep -vE 'max channels: 0|fontconfig'; then failed=1; fi
done
grep -h '^RANKING' "$logs"/* | sort | uniq -c
[ "$(grep -h '^RANKING' "$logs"/* | sort -u | wc -l)" -eq 1 ] || { echo "marcadores distintos"; failed=1; }
grep -h '^RESULT' "$logs"/* | grep -oE '^RESULT server|corrections=[0-9]+|confirmed=[^)]*\)|starved=\S+|missing=[0-9]+|viewDelayAvg=\S+|hits=[0-9]+|hitGap(Avg|Max)=\S+|covered=[0-9]+|leaks=[0-9]+|tick(Avg|Max)=\S+| (in|out)=[0-9]+kbps' | paste -sd' ' - | sed 's/ corrections/\n  corrections/g'
# Unas pocas correcciones son normales (choques, tirones). Más del 2 % de los snapshots, no.
grep -h '^RESULT rtt' "$logs"/* | grep -oE 'corrections=[0-9]+ \([0-9.]+' | awk -F'(' '$2 > 2 { print "desincronización: " $0 ")"; bad = 1 } END { exit bad }' || failed=1
[ $failed = 0 ] && echo "8 CLIENTES: correcto" || { echo "8 CLIENTES: con fallos"; for n in "${names[@]}"; do echo "--- $n"; tail -8 "$logs/$n"; done; exit 1; }
