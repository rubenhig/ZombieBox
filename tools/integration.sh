#!/usr/bin/env bash
# Prueba el juego real sin interfaz. A la vez: zombies con dos clientes, un jugador y
# un Deathmatch con cuatro bots y mala red, un Último en pie en el que uno entra tarde y otro
# se va, tres partidas sorteadas seguidas, una
# persona contra bots del servidor, una que pide la revancha y vuelve a entrar sin cerrar la conexión
# anterior, y errores de conexión desde el menú.
# Uso: tools/integration.sh   (GODOT=/ruta/a/godot para elegir binario; NO_BUILD=1 si ya está compilado)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh

[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
[ -d .godot/imported ] || "$GODOT" --headless --path . --import

port="${PORT:-7790}"
logs="$(mktemp -d)"
mkdir "$logs/playtest"
pids=()
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null || true; done; rm -rf "$logs"; }
trap cleanup EXIT

names=()
run() { # nombre, argumentos
  local name="$1"; shift
  "$GODOT" --headless --path . -- --probe "$name" "$@" >"$logs/$name" 2>&1 &
  pids+=($!); names+=("$name")
}

bad_net=(--sim-rtt 100 --sim-jitter 5 --sim-loss 0.02)
run server --server --mode zombies --port "$port"
run dm-server --server --mode deathmatch --port "$((port + 1))" --min-players 4 --max-players 4 --kill-limit 4 --match-seconds 60 --tuning --match-log --playtest-dir "$logs/playtest" "${bad_net[@]}"
run ls-server --server --mode last-standing --port "$((port + 3))" --min-players 3 --rounds 2 --round-seconds 20 "${bad_net[@]}"
run raffle-server --server --port "$((port + 4))" --min-players 2 --rounds 1 --round-seconds 12 --match-seconds 10 --results-seconds 2 "${bad_net[@]}"
run bots-server --server --mode last-standing --map patio --bots 4 --port "$((port + 5))" --rounds 9 --round-seconds 15 "${bad_net[@]}"
run tdm-server --server --mode teams --port "$((port + 6))" --min-players 4 --kill-limit 6 --match-seconds 40 "${bad_net[@]}"
run single --single-player --bot
sleep 2
run stays --connect 127.0.0.1 --port "$port" --bot --bot-peaceful
run leaves --connect 127.0.0.1 --port "$port" --bot --bot-peaceful
for c in dm-asks dm-1 dm-2 dm-3; do run "$c" --connect 127.0.0.1 --port "$((port + 1))" --bot "${bad_net[@]}"; done
for c in ls-1 ls-2 ls-leaves; do run "$c" --connect 127.0.0.1 --port "$((port + 3))" --bot --round-seconds 20 "${bad_net[@]}"; done
for c in tdm-1 tdm-2 tdm-3 tdm-4; do run "$c" --connect 127.0.0.1 --port "$((port + 6))" --bot "${bad_net[@]}"; done
for c in raffle-1 raffle-2; do run "$c" --connect 127.0.0.1 --port "$((port + 4))" --bot "${bad_net[@]}"; done
run bots-1 --connect 127.0.0.1 --port "$((port + 5))" --bot "${bad_net[@]}"

run dm-full --port "$((port + 1))"
run old-version --port "$((port + 1))" --fake-version 0.0.1
run no-server --port "$((port + 2))"
sleep 6
run raffle-late --connect 127.0.0.1 --port "$((port + 4))" --bot "${bad_net[@]}"
run bots-2 --connect 127.0.0.1 --port "$((port + 5))" --bot "${bad_net[@]}"
run ls-late --connect 127.0.0.1 --port "$((port + 3))" --bot --round-seconds 20 "${bad_net[@]}"

# Lo que no comparte partida con nadie, al acabar lo demás: las máquinas de GitHub no dan para todo a la vez.
for p in "${pids[@]}"; do while kill -0 "$p" 2>/dev/null; do sleep 0.5; done; done
run return-server --server --mode teams --map patio --bots 4 --port "$((port + 7))" --match-seconds 20 "${bad_net[@]}"
run practice --kill-limit 3 --match-seconds 40
sleep 2
run return-client --port "$((port + 7))" "${bad_net[@]}"

failed=0
for i in "${!pids[@]}"; do
  name="${names[$i]}"
  code=0; wait "${pids[$i]}" || { code=$?; failed=1; echo "$name acabó con código $code"; }
  grep -E '^PROBE.*(OK|FAIL)' "$logs/$name" || true
  grep -q "^PROBE $name: OK" "$logs/$name" || failed=1
  # Un error de Godot o una excepción también es un fallo.
  # Salvo este: Godot intenta replicar a un cliente que acaba de irse. No tiene efecto.
  # Lo que Godot escribe al cerrarse, después del OK, no es de la partida.
  if sed "/^PROBE $name: OK/q" "$logs/$name" | grep -nE '^(ERROR|SCRIPT ERROR|FATAL)|Unhandled|Exception' | grep -vE 'Unable to send packet on channel 0, max channels: 0|Unable to load fontconfig'; then
    failed=1
    grep -m1 -A14 -E 'Exception' "$logs/$name" | cut -c1-220 || true
  fi
done
# Todos los clientes del Deathmatch deben ver el mismo marcador.
grep -h '^RANKING' "$logs"/dm-* | sort | uniq -c
[ "$(grep -h '^RANKING' "$logs"/dm-* | sort -u | wc -l)" -eq 1 ] || { echo 'marcadores distintos'; failed=1; }
[ "$(grep -h '^RANKING' "$logs"/ls-* | sort -u | wc -l)" -eq 1 ] || { echo 'marcadores distintos en Último en pie'; failed=1; }
grep -h '^PARTIDAS' "$logs"/raffle-* | sort | uniq -c || true
[ "$(grep -h '^PARTIDAS' "$logs"/raffle-* | sort -u | wc -l)" -eq 1 ] || { echo 'no todos han jugado a lo mismo'; failed=1; }
[ "$(grep -h '^RANKING' "$logs"/tdm-* | sort -u | wc -l)" -eq 1 ] || { echo 'marcadores distintos por equipos'; failed=1; }
# El ajuste guardado y el resumen de la partida.
grep -q '"respawn": *2' "$logs/playtest/tuning.json" || { echo 'no se guardó el ajuste'; failed=1; }
grep -q 'respawn = 2' "$logs"/playtest/playtests/*.txt || { echo 'falta el resumen de la partida'; failed=1; }
grep -h '^SONIDOS' "$logs"/dm-* || true
grep -h '^RESULT' "$logs"/dm-* "$logs"/tdm-* "$logs"/ls-* "$logs"/raffle-* "$logs"/bots-* || true
[ $failed = 0 ] && echo "INTEGRACIÓN: correcta" || { echo "INTEGRACIÓN: con fallos"; for n in "${names[@]}"; do echo "--- $n"; tail -25 "$logs/$n"; done; exit 1; }
