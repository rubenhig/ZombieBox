#!/usr/bin/env bash
# Último en pie con 8 clientes, 100 ms y 2 % de pérdida. Falla si hay errores, si alguien ve
# otro marcador o recibe lo que no debe. Uso: tools/rounds8.sh [rondas para ganar, 2] [segundos de la caja, 25]
# PLAYERS=4 MAP=patio cambia cuántos juegan y dónde; CARD=dark fija una carta.
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
players="${PLAYERS:-8}"; rounds="${1:-2}"; seconds="${2:-25}"; port="${PORT:-7765}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
logs="$(mktemp -d)"
trap 'kill $(jobs -p) 2>/dev/null || true; rm -rf "$logs"' EXIT
args=(--port "$port" --round-seconds "$seconds" --sim-rtt 100 --sim-jitter 5 --sim-loss 0.02)
names=(ls-server $(seq -f 'ls-%g' "$players")); pids=()
run() { "$GODOT" --headless --path . -- --probe "$1" "${@:2}" "${args[@]}" >"$logs/$1" 2>&1 & pids+=($!); }
run ls-server --server --mode last-standing ${CARD:+--card "$CARD"} --map "${MAP:-warehouse}" --min-players "$players" --rounds "$rounds"
sleep 2
# La mitad con cada pareja de objetos.
for c in "${names[@]:1}"; do
  [ $(( ${c#ls-} % 2 )) = 1 ] && items=barricade,decoy || items=barrel,alarm
  run "$c" --connect 127.0.0.1 --bot --items "$items"
done
failed=0
for i in "${!pids[@]}"; do
  n="${names[$i]}"
  wait "${pids[$i]}" || failed=1
  grep -E "^PROBE $n: (OK|FAIL)" "$logs/$n" || failed=1
  if sed "/^PROBE $n: OK/q" "$logs/$n" | grep -E '^(ERROR|SCRIPT ERROR|FATAL)|Unhandled|Exception' | grep -vE 'max channels: 0|fontconfig'; then failed=1; fi
done
grep -h '^RANKING' "$logs"/* | sort | uniq -c
[ "$(grep -h '^RANKING' "$logs"/* | sort -u | wc -l)" -eq 1 ] || { echo "marcadores distintos"; failed=1; }
echo "siguieron a otro al caer: $(grep -h 'he seguido a otro al caer: True' "$logs"/* | wc -l) de $players"
grep -h '^LastStandingMode' "$logs/ls-server" || true
grep -h '^RESULT' "$logs"/* | grep -oE 'server|corrections=[^)]*\)|leaks=[0-9]+|tick(Avg|Max)=[^ ]+' | paste -sd' ' - | sed 's/ corrections/\n  corrections/g'
# Más del 2 % de los snapshots con corrección es una desincronización, no un choque.
grep -h '^RESULT rtt' "$logs"/* | grep -oE 'corrections=[0-9]+ \([0-9.]+' | awk -F'(' '$2 > 2 { print "desincronización: " $0 ")"; bad = 1 } END { exit bad }' || failed=1
[ $failed = 0 ] && echo "$players CLIENTES POR RONDAS: correcto" || { echo "$players CLIENTES POR RONDAS: con fallos"; for n in "${names[@]}"; do echo "--- $n"; tail -8 "$logs/$n"; done; exit 1; }
