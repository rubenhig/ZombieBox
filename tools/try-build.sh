#!/usr/bin/env bash
# Comprueba una versión exportada: juega sola y juega en red, con un servidor y dos clientes.
# Uso: tools/try-build.sh ruta/al/ejecutable
set -uo pipefail
game="$1"; port=7795; logs="$(mktemp -d)"; pids=(); names=()
run() { "$game" --headless --log-file "$logs/$1" -- --probe "$1" "${@:2}" >/dev/null 2>&1 & pids+=($!); names+=("$1"); }
run single --single-player --bot
run server --server --mode zombies --port $port
sleep 5
run stays --connect 127.0.0.1 --port $port --bot --bot-peaceful
run leaves --connect 127.0.0.1 --port $port --bot --bot-peaceful
failed=0
for i in "${!pids[@]}"; do
  wait "${pids[$i]}" || failed=1
  n="${names[$i]}"
  grep -E "^PROBE $n: (OK|FAIL)" "$logs/$n" || { echo "$n: sin resultado"; failed=1; }
done
[ $failed = 0 ] && echo "VERSIÓN: correcta" || { for n in "${names[@]}"; do echo "--- $n"; tail -30 "$logs/$n"; done; exit 1; }
