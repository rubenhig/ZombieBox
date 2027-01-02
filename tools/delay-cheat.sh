#!/usr/bin/env bash
# Mide si mentir con el retraso con el que se ve da ventaja (#204). En cada partida juegan cuatro bots con el
# misma arma (MAIN, la ametralladora): uno limpio, uno que declara siempre el máximo, uno que declara un retraso al azar en cada disparo
# y uno que en cada disparo declara el que hace que su bala dé. Se juega dos veces: con el servidor fiándose de
# lo que declaran (--trust-delay, como antes) y acotándolo (ver ViewDelay). Cuenta impactos por cada 100 disparos.
# RTTS, JITTER y LOSS cambian la red simulada. KEEP=carpeta guarda lo que dice cada proceso.
# Uso: tools/delay-cheat.sh [segundos]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
seconds="${1:-60}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet

pids=(); logs="$(mktemp -d)"
trap 'for p in "${pids[@]}"; do kill "$p" 2>/dev/null || true; done; rm -rf "$logs"' EXIT
port="${PORT:-7840}"
for server in trust bound; do
  for rtt in ${RTTS:-0 50 100}; do
    port=$((port + 1))
    common=(--port "$port" --sandbox --probe measure --sim-rtt "$rtt" --sim-jitter "${JITTER:-5}" --sim-loss "${LOSS:-0.02}" --mode deathmatch --map arena --main "${MAIN:-machine_gun}")
    trust=(); [ $server = bound ] || trust=(--trust-delay)
    "$GODOT" --headless --path . -- --server --min-players 4 "${common[@]}" "${trust[@]}" --seconds "$((seconds + 1))" >"$logs/$server-$rtt-server" 2>&1 & pids+=($!)
    sleep 1
    for kind in clean max random best; do
      cheat=(); [ $kind = clean ] || cheat=(--cheat-delay "$kind")
      "$GODOT" --headless --path . -- --connect 127.0.0.1 --bot "${common[@]}" "${cheat[@]}" --seconds "$seconds" >"$logs/$server-$rtt-$kind" 2>&1 & pids+=($!)
    done
  done
done
failed=0
for p in "${pids[@]}"; do wait "$p" || failed=1; done
echo "Impactos que da el servidor por cada 100 disparos (y de los que se ven en pantalla, cuántos confirma):"
for server in trust bound; do
  [ $server = trust ] && echo " Fiándose de lo declarado:" || echo " Acotándolo:"
  for kind in clean max random best; do
    for rtt in ${RTTS:-0 50 100}; do
      sed -nE 's/^RESULT.* shots=([0-9]+) seenHits=([0-9]+) confirmed=([0-9]+) .*unseenHits=([0-9]+).*/\1 \2 \3 \4/p' "$logs/$server-$rtt-$kind" \
        | awk -v rtt="$rtt" '{ printf "%s %s %s %s %s\n", rtt, $1, $2, $3, $4 }'
    done | awk -v kind="$kind" '
      { shots += $2; seen += $3; confirmed += $4; hits += $4 + $5; each = each sprintf(" %sms:%.0f", $1, $2 ? 100 * ($4 + $5) / $2 : 0) }
      END { printf "  %-6s %5.1f de cada 100 (%d de %d disparos;%s); confirma %d de %d vistos\n", kind, shots ? 100 * hits / shots : 0, hits, shots, each, confirmed, seen }'
  done
  cat "$logs/$server"-*-best | sed -nE 's/^RESULT.* cheatShots=([0-9]+) cheatHits=([0-9]+).*/\1 \2/p' \
    | awk '{ shots += $1; hits += $2 } END { printf "  best: en %d disparos ha mentido para dar seguro; el servidor le ha dado %d\n", shots, hits }'
  cat "$logs/$server"-*-server | sed -nE 's/^RESULT.* boundedShots=([0-9]+).*/\1/p' | awk '{ n += $1 } END { printf "  disparos rebobinados con otro retraso que el declarado: %d\n", n }'
done
[ -z "${KEEP:-}" ] || cp -r "$logs" "$KEEP"
if for f in "$logs"/*; do sed '/^PROBE measure: OK/q' "$f"; done | grep -E '^(ERROR|SCRIPT ERROR)|Exception|FAIL' | grep -v 'Unable to send packet on channel 0, max channels: 0'; then failed=1; fi
exit $failed
