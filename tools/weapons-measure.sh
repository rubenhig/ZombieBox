#!/usr/bin/env bash
# Equilibrio de las armas (~1 min). Primero, segundos que tarda cada una en eliminar a alguien que va de lado a
# lado, quieto o andando quien dispara. Después, duelos entre dos bots, cada principal contra cada una de las demás,
# en cuatro mapas a la vez y a toda velocidad: unos empiezan en dos puntos del mapa y otros cara a cara. Los bots no
# son personas: sirve para comparar un cambio con lo de antes.
# Uso: tools/weapons-measure.sh [duelos de cada clase por pareja y mapa, 8]
# AIM=1 hace en su lugar duelos de cada arma entre uno que apunta siempre y otro que nunca, a tres distancias.
# MAPS="patio offices" cambia dónde; TTK=1 hace solo la primera tabla; NO_BUILD=1 si ya está compilado.
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
logs="$(mktemp -d)"
trap 'kill $(jobs -p) 2>/dev/null || true; rm -rf "$logs"' EXIT
run() { "$GODOT" --headless --fixed-fps 10 --path . -- --single-player --mode deathmatch --bots 2 --kill-limit 1000000 --match-seconds 10000000 "$@" 2>&1; }
run --map patio --rounds 300 --probe ttk-measure >"$logs/ttk" & pids=($!)
seed=0
probe=duel-measure
[ -n "${TTK:-}" ] && MAPS=" "
[ -n "${AIM:-}" ] && probe=aim-measure
for map in ${MAPS:-warehouse offices patio corridors}; do
  seed=$((seed + 1))
  run --map "$map" --rounds "${1:-8}" --port "$seed" --probe $probe >"$logs/duel-$map" & pids+=($!)
done
failed=0
for p in "${pids[@]}"; do wait "$p" || failed=1; done
grep -h -E '^PROBE.*FAIL|Exception' "$logs"/* && failed=1
echo "SEGUNDOS HASTA ELIMINAR (- si no suele conseguirlo en 15)"
sed -n 's/^MEDIDA //p' "$logs/ttk" | column -t -s '|'
[ -z "${TTK:-}" ] || exit $failed
if [ -n "${AIM:-}" ]; then
  printf '\nAPUNTAR SIEMPRE contra NO APUNTAR: %% que gana quien apunta, según a qué distancia empiezan, con su margen al 95 %%\n'
  cat "$logs"/duel-* | awk '$1 == "APUNTAR" { gun[$2]; band[$3]; if ($4 == "nadie") { none++; next } n[$2, $3]++; if ($4 == "apunta") w[$2, $3]++ }
    END { m = split("120-200 300-420 550-800", b); line = "."; for (i = 1; i <= m; i++) line = line " " b[i]; print line
      for (g in gun) { line = g; for (i = 1; i <= m; i++) { c = n[g, b[i]]; p = c ? w[g, b[i]] / c : 0; line = line " " (c ? sprintf("%.0f±%.0f", 100 * p, 196 * sqrt(p * (1 - p) / c)) : "?") } print line }
      printf "sin_ganador: %d\n", none }' | column -t
  exit $failed
fi
for kind in lejos cerca; do
  [ $kind = lejos ] && start="desde dos puntos del mapa" || start="cara a cara, a 150-250 px"
  printf '\nDUELOS %s: %% que gana la fila a la columna, con su margen al 95 %%\n' "$start"
  cat "$logs"/duel-* | awk -v kind=$kind '$1 == "DUELO" && $2 == kind {
      name[$3]; name[$4]; if ($5 == "nadie") { none++; next }
      win[$5, $5 == $3 ? $4 : $3]++; n[$3, $4]++; n[$4, $3]++; all[$3]++; all[$4]++; wins[$5]++; total++; seconds += $7 }
    function share(w, c) { p = w / c; return sprintf("%.0f±%.0f", 100 * p, 196 * sqrt(p * (1 - p) / c)) }
    END {
      line = "."; for (b in name) line = line " " b; print line, "TODAS"
      for (a in name) { line = a; for (b in name) line = line " " (a == b ? "." : n[a, b] ? share(win[a, b], n[a, b]) : "?"); print line, share(wins[a], all[a]) }
      printf "%d_duelos,_%d_sin_ganador,_%.1f_s_de_media\n", total, none, seconds / total }' | column -t | tr _ ' '
done
printf '\nPUNTERÍA de los bots: '
cat "$logs"/duel-* | awk '$1 == "PUNTERÍA" { f[$2] += $3; h[$2] += $4 } END { for (w in f) printf "%s %.0f %% de %d   ", w, 100 * h[w] / f[w], f[w]; print "" }'
exit $failed
