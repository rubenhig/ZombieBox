#!/usr/bin/env bash
# Servidores de partida para las salas: varios procesos en reserva, cada uno en su puerto. Cada uno
# juega una partida, se apaga y se vuelve a arrancar limpio.
# Necesita HTTP_KEY y TICKET_SECRET (están en el .env de ZombieBox-backend).
# Uso: BACKEND=http://127.0.0.1:7350 PUBLIC_ADDRESS=127.0.0.1 tools/host.sh [cuántos, 2] [primer puerto, 7800]
set -euo pipefail
cd "$(dirname "$0")/.."
: "${HTTP_KEY:?falta}" "${TICKET_SECRET:?falta}"
export HTTP_KEY TICKET_SECRET
source tools/godot-path.sh
count="${1:-2}"; first="${2:-7800}"

children=()
trap 'kill "${children[@]}" 2>/dev/null || true' EXIT
trap 'exit 0' INT TERM
keep() { # puerto
  local child=
  trap 'kill "$child" 2>/dev/null; exit 0' TERM
  while true; do
    "$GODOT" --headless --path . -- --host "$(hostname)-$1" --port "$1" --backend "${BACKEND:-http://127.0.0.1:7350}" --public-address "${PUBLIC_ADDRESS:-127.0.0.1}" ${HOST_ARGS:-} &
    child=$!
    wait "$child" || sleep 2 # si falla al arrancar, sin prisa
  done
}
for ((i = 0; i < count; i++)); do keep "$((first + i))" & children+=($!); done
wait
