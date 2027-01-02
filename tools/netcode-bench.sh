#!/usr/bin/env bash
# Mide el netcode del juego real con mala red: servidor y tres bots, con 50, 100 y 150 ms a la vez.
# RTTS, JITTER y LOSS cambian la red simulada: RTTS="0 50 100 150" JITTER=15 LOSS=0.05. KEEP=carpeta guarda lo que dice cada proceso.
# Uso: tools/netcode-bench.sh [segundos]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
seconds="${1:-30}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet

pids=(); logs="$(mktemp -d)"
trap 'for p in "${pids[@]}"; do kill "$p" 2>/dev/null || true; done; rm -rf "$logs"' EXIT
port="${PORT:-7820}"
# Con tres bots por servidor hay impactos de sobra en medio minuto. Mapa abierto para que se vean.
for rtt in ${RTTS:-50 100 150}; do
  port=$((port + 1))
  common=(--port "$port" --sandbox --probe measure --sim-rtt "$rtt" --sim-jitter "${JITTER:-5}" --sim-loss "${LOSS:-0.02}" --mode deathmatch --map arena ${EXTRA:-})
  "$GODOT" --headless --path . -- --server --min-players 3 "${common[@]}" --seconds "$((seconds + 1))" >"$logs/$rtt-s" 2>&1 & pids+=($!)
  sleep 1
  for n in 1 2 3; do
    "$GODOT" --headless --path . -- --connect 127.0.0.1 --bot "${common[@]}" --seconds "$seconds" >"$logs/$rtt-c$n" 2>&1 & pids+=($!)
  done
done
failed=0
for p in "${pids[@]}"; do wait "$p" || failed=1; done
grep -h '^RESULT' "$logs"/* | sort -t= -k2 -n
echo "Impactos vistos por quien dispara que confirma el servidor:"
for rtt in ${RTTS:-50 100 150}; do
  cat "$logs/$rtt"-c* | sed -nE 's/^RESULT.* seenHits=([0-9]+) confirmed=([0-9]+).*/\1 \2/p' \
    | awk -v rtt="$rtt" '{a+=$1; b+=$2} END {printf "  %s ms: %d de %d (%.1f%%)\n", rtt, b, a, a ? 100*b/a : 0}'
done
echo "Balas ajenas, en la pantalla de quien las recibe:"
for rtt in ${RTTS:-50 100 150}; do
  cat "$logs/$rtt"-c* | sed -nE 's/^RESULT.* inHits=([0-9]+) inCrossed=([0-9]+) inUntouched=([0-9]+).*/\1 \2 \3/p' \
    | awk -v rtt="$rtt" '{a+=$1; b+=$2; c+=$3} END {printf "  %s ms: %d dan; %d lo cruzan sin dar; %d dan sin tocarlo\n", rtt, a, b, c}'
done
[ -z "${KEEP:-}" ] || cp -r "$logs" "$KEEP"
# El error excluido es de Godot al replicar a un cliente que acaba de irse. No tiene efecto.
if for f in "$logs"/*; do sed '/^PROBE measure: OK/q' "$f"; done | grep -E '^(ERROR|SCRIPT ERROR)|Exception|FAIL' | grep -v 'Unable to send packet on channel 0, max channels: 0'; then failed=1; fi
exit $failed
