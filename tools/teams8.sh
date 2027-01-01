#!/usr/bin/env bash
# Partida por equipos con 8 clientes, 100 ms y 2 % de pérdida (~60 s). Falla si hay errores, si
# alguien ve otro marcador o recibe lo que ni él ni sus compañeros ven. Cada bot lanza por turnos
# humos y cegadoras cada 4 s, así que hay muchos a la vez: GADGETS=0 los quita. La mitad lleva la
# silenciada: falla si alguien se entera de un disparo suyo que no ve, o si no ha habido ninguno con
# que comprobarlo.
# Uso: tools/teams8.sh [segundos de partida, 45 por defecto]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
players="${PLAYERS:-8}"; seconds="${1:-45}"; port="${PORT:-7775}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
logs="$(mktemp -d)"
trap 'kill $(jobs -p) 2>/dev/null || true; rm -rf "$logs"' EXIT
# Sin tope de bajas a mano: si acaba a los pocos segundos, no da tiempo a ver cegadoras.
args=(--port "$port" --match-seconds "$seconds" --kill-limit 500 --sim-rtt 100 --sim-jitter 5 --sim-loss 0.02)
names=(tdm-server $(seq -f 'tdm-%g' "$players")); pids=()
run() { "$GODOT" --headless --path . -- --probe "$1" "${@:2}" "${args[@]}" >"$logs/$1" 2>&1 & pids+=($!); }
run tdm-server --server --mode teams --map "${MAP:-warehouse}" --min-players "$players" --gadgets "${GADGETS:-15}"
sleep 2
for c in "${names[@]:1}"; do mains=(--main silenced); [ $(((${c#tdm-} - 1) % 4)) -lt 2 ] || mains=(); run "$c" --connect 127.0.0.1 --bot "${mains[@]}"; done
failed=0
for i in "${!pids[@]}"; do
  n="${names[$i]}"
  wait "${pids[$i]}" || failed=1
  grep -E "^PROBE $n: (OK|FAIL)" "$logs/$n" || failed=1
  if sed "/^PROBE $n: OK/q" "$logs/$n" | grep -E '^(ERROR|SCRIPT ERROR|FATAL|FUGA)|Unhandled|Exception' | grep -vE 'max channels: 0|fontconfig'; then failed=1; fi
done
grep -h '^RANKING' "$logs"/* | sort | uniq -c
[ "$(grep -h '^RANKING' "$logs"/* | sort -u | wc -l)" -eq 1 ] || { echo "marcadores distintos"; failed=1; }
grep -h '^RESULT' "$logs"/* | grep -oE '^RESULT server|corrections=[^)]*\)|err(Avg|Max)=\S+|minGap=\S+|jumps=\S+|adjusts=\S+|starved=\S+|leaks=[0-9]+|tick(Avg|Max)=\S+| (in|out)=[0-9]+kbps' | paste -sd' ' - | sed 's/ corrections/\n  corrections/g'
# Balas silenciadas de alguien a la vista, y las que han cruzado la vista sin decir de dónde salían.
grep -h '^SILENCIADAS' "$logs"/* | awk -F'[= ]' '{ seen += $3; passing += $6 } END { print "silenciadas: vistas " seen ", de paso " passing; exit !(seen && passing) }' || { echo "no se ha comprobado la silenciada"; failed=1; }
# Con cegadoras, alguien tiene que haber jugado cegado: si no, no se ha comprobado que no reciba de más.
grep -h ': cegadoras' "$logs/tdm-server" || true
if [ "${GADGETS:-15}" != 0 ]; then
  blind=$(grep -hoE 'estados recibidos cegado [0-9]+' "$logs"/* | awk '{ n += $4 } END { print n + 0 }')
  echo "estados recibidos estando cegado: $blind"
  [ "$blind" -gt 200 ] || { echo "casi nadie ha jugado cegado"; failed=1; }
fi
# Unas pocas correcciones son normales (choques, tirones). Más del 2 % de los snapshots, no.
grep -h '^RESULT rtt' "$logs"/* | grep -oE 'corrections=[0-9]+ \([0-9.]+' | awk -F'(' '$2 > 2 { print "desincronización: " $0 ")"; bad = 1 } END { exit bad }' || failed=1
[ $failed = 0 ] && echo "8 CLIENTES POR EQUIPOS: correcto" || { echo "8 CLIENTES POR EQUIPOS: con fallos"; for n in "${names[@]}"; do echo "--- $n"; tail -8 "$logs/$n"; done; exit 1; }
