#!/usr/bin/env bash
# Zombies con 4 clientes que se defienden, 100 ms y 2 % de pérdida. Falla si hay errores, si alguien
# recibe a un enemigo que no ve o si la predicción se desvía.
# Uso: tools/zombies4.sh [oleada inicial, 1] [segundos, 45]. POINTS=n da puntos para comprar
# y EVENT=potato|zone|magnet|dark pone ese evento en todas las oleadas,
# y EVENT=pack|move|fireworks, ese tema.
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
wave="${1:-1}"; seconds="${2:-45}"; port="${PORT:-7785}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
[ -d .godot/imported ] || "$GODOT" --headless --path . --import
logs="$(mktemp -d)"
trap 'kill $(jobs -p) 2>/dev/null || true; rm -rf "$logs"' EXIT
args=(--port "$port" --seconds "$seconds" --sim-rtt "${RTT:-100}" --sim-jitter 5 --sim-loss "${LOSS:-0.02}")
run() { "$GODOT" --headless --path . -- --probe "$1" "${@:2}" "${args[@]}" >"$logs/$1" 2>&1 & pids+=($!); }
pids=(); names=(z-server z-1 z-2 z-3 z-4)
run z-server --server --mode zombies --min-players 4 --wave "$wave" --points "${POINTS:-0}" ${EVENT:+--event "$EVENT"} --match-seconds "$((seconds - 5))"
sleep 2
for c in "${names[@]:1}"; do run "$c" --connect 127.0.0.1 --bot ${EVENT:+--event "$EVENT"}; done
failed=0
for i in "${!pids[@]}"; do
  n="${names[$i]}"
  wait "${pids[$i]}" || failed=1
  grep -E "^PROBE $n: (OK|FAIL)" "$logs/$n" || failed=1
  if sed "/^PROBE $n: OK/q" "$logs/$n" | grep -E '^(ERROR|SCRIPT ERROR|FATAL)|Unhandled|Exception' | grep -vE 'max channels: 0|fontconfig'; then failed=1; fi
done
grep -hE '^(OLEADAS|COMPRAS|CAÍDAS|EVENTOS|SONIDOS|LOGROS)' "$logs"/* || true
grep -h '^FUGA' "$logs"/* | head -5 || true
grep -h '^RESULT' "$logs"/* | grep -oE '^RESULT server|corrections=[^)]*\)|err(Avg|Max)=\S+|confirmed=[^)]*\)|leaks=[0-9]+|lead=[0-9]+t|tick(Avg|Max)=\S+| (in|out)=[0-9]+kbps' | paste -sd' ' - | sed 's/ corrections/\n  corrections/g'
# Los enemigos empujan: se admite algo más que entre jugadores.
grep -h '^RESULT rtt' "$logs"/* | grep -oE 'corrections=[0-9]+ \([0-9.]+' | awk -F'(' '$2 > 4 { print "desincronización: " $0 ")"; bad = 1 } END { exit bad }' || failed=1
[ $failed = 0 ] && echo "ZOMBIES: correcto" || { echo "ZOMBIES: con fallos"; for n in "${names[@]}"; do echo "--- $n"; tail -8 "$logs/$n"; done; exit 1; }
