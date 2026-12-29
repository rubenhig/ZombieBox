#!/usr/bin/env bash
# Prueba el juego real sin interfaz: servidor con dos clientes y, a la vez, un jugador.
# Uso: tools/integration.sh   (GODOT=/ruta/a/godot para elegir binario; NO_BUILD=1 si ya está compilado)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh

[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
[ -d .godot/imported ] || "$GODOT" --headless --path . --import

port="${PORT:-7790}"
logs="$(mktemp -d)"
pids=()
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null || true; done; rm -rf "$logs"; }
trap cleanup EXIT

names=()
run() { # nombre, argumentos
  local name="$1"; shift
  "$GODOT" --headless --path . -- --probe "$name" "$@" >"$logs/$name" 2>&1 &
  pids+=($!); names+=("$name")
}

run server --server --port "$port"
run single --single-player --bot
sleep 2
run stays --connect 127.0.0.1 --port "$port" --bot --bot-peaceful
run leaves --connect 127.0.0.1 --port "$port" --bot --bot-peaceful

failed=0
for i in "${!pids[@]}"; do
  wait "${pids[$i]}" || failed=1
  name="${names[$i]}"
  grep '^PROBE' "$logs/$name" || true
  grep -q "^PROBE $name: OK" "$logs/$name" || failed=1
  # Un error de Godot o una excepción también es un fallo.
  if grep -nE '^(ERROR|SCRIPT ERROR|FATAL)|Unhandled|Exception' "$logs/$name"; then failed=1; fi
done
[ $failed = 0 ] && echo "INTEGRACIÓN: correcta" || { echo "INTEGRACIÓN: con fallos"; for n in "${names[@]}"; do echo "--- $n"; tail -40 "$logs/$n"; done; exit 1; }
