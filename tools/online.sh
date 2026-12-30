#!/usr/bin/env bash
# Cuentas y salas de punta a punta: un backend aparte con su base de datos, un servidor de partidas,
# dos jugadores que se registran y juegan dos partidas, y uno que intenta entrar sin pase (~1 min).
# Necesita Docker y el repositorio ZombieBox-backend al lado (o BACKEND_DIR=...).
# Uso: tools/online.sh [carpeta para guardar imágenes de las pantallas]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
backend="${BACKEND_DIR:-../ZombieBox-backend}"; shots="${1:-}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
"$backend/scripts/setup.sh"
export PORT="${PORT:-17360}" CONSOLE_PORT="${CONSOLE_PORT:-17361}"
export COMPOSE_PROJECT_NAME="zombiebox-online-$PORT"
game=$((PORT + 100)); logs="$(mktemp -d)"
compose() { docker compose --project-directory "$backend" "$@"; }
pids=()
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null || true; done; compose down -v --timeout 2 >/dev/null 2>&1; rm -rf "$logs"; }
trap cleanup EXIT
compose up -d --wait --quiet-pull >/dev/null 2>&1 || { compose logs nakama | tail -20; exit 1; }

HTTP_KEY="$(sed -n 's/^HTTP_KEY=//p' "$backend/.env")" TICKET_SECRET="$(sed -n 's/^TICKET_SECRET=//p' "$backend/.env")" BACKEND="http://127.0.0.1:$PORT" \
  HOST_ARGS="--sim-rtt 60" tools/host.sh 1 "$game" >"$logs/host" 2>&1 & pids+=($!)
run() { # nombre, argumentos
  local name="$1" screen=(--headless); shift
  [ -z "$shots" ] || [ "$name" != online-lead ] || screen=(--windowed --resolution 1280x720 --audio-driver Dummy)
  "$GODOT" "${screen[@]}" --path . -- --probe "$name" --backend "http://127.0.0.1:$PORT" --port "$game" --bot "$@" >"$logs/$name" 2>&1 &
}
[ -z "$shots" ] || mkdir -p "$shots"
run online-lead --name Lola ${shots:+--playtest-dir "$shots"}; lead=$!
run online-mate --name Marcos; mate=$!
run online-intruder; intruder=$!
pids+=($lead $mate $intruder)
failed=0
for p in $lead $mate $intruder; do wait "$p" || failed=1; done
grep -hE '^PROBE' "$logs"/online-* || true
# Lo que Godot escribe al cerrarse, después del OK, no es de la partida.
for f in "$logs"/*; do
  if sed '/^PROBE .*: OK/q' "$f" | grep -nE '^(ERROR|SCRIPT ERROR|FATAL)|Unhandled|Exception' | grep -vE 'Unable to load fontconfig|Unable to send packet on channel 0'; then failed=1; echo "  en $(basename "$f")"; fi
done
grep -E '^GameHost' "$logs/host"
[ $failed = 0 ] && echo "ONLINE: correcto" || { echo "ONLINE: con fallos"; tail -n 25 "$logs"/*; compose logs nakama | grep -v '"level":"info"' | tail -10; exit 1; }
