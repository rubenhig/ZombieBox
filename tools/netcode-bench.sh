#!/usr/bin/env bash
# Mide el netcode del juego real con mala red: servidor y dos bots, con 50, 100 y 150 ms a la vez.
# Uso: tools/netcode-bench.sh [segundos]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
seconds="${1:-30}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet

pids=(); logs="$(mktemp -d)"
trap 'for p in "${pids[@]}"; do kill "$p" 2>/dev/null || true; done; rm -rf "$logs"' EXIT
port=7820
for rtt in 50 100 150; do
  port=$((port + 1))
  common=(--port "$port" --sandbox --probe measure --sim-rtt "$rtt" --sim-jitter 5 --sim-loss 0.02)
  "$GODOT" --headless --path . -- --server "${common[@]}" --seconds "$((seconds + 1))" >"$logs/$rtt-s" 2>&1 & pids+=($!)
  sleep 1
  for n in 1 2; do
    "$GODOT" --headless --path . -- --connect 127.0.0.1 --bot --bot-peaceful "${common[@]}" --seconds "$seconds" >"$logs/$rtt-c$n" 2>&1 & pids+=($!)
  done
done
failed=0
for p in "${pids[@]}"; do wait "$p" || failed=1; done
grep -h '^RESULT' "$logs"/* | sort -t= -k2 -n
if grep -hE '^(ERROR|SCRIPT ERROR)|Exception|FAIL' "$logs"/*; then failed=1; fi
exit $failed
