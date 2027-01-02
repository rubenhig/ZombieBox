#!/usr/bin/env bash
# Asomarse, que te den y volver a cubierto, con el impulso y corriendo, con 100 ms (~1 min; prueba, #194). Cuántas balas te
# dan desde que decides volver y cuántas cuando en tu pantalla ya te tapa la pared. Dispara alguien que no falla.
# POPS=13 mide otra cosa, sin red: cuánto tarda en verse a alguien al salir de un salto, con ese retraso en ticks (13 son 100 ms).
# CORNERS=1, también sin red: cuántos saltos a cubierto se quedan cortos por rozar una esquina, sin rodearla y rodeándola.
# Uso: tools/peek-measure.sh [segundos, 50]   (RTT=100, MAP=warehouse, PAIRS=2 parejas de cada; NO_BUILD=1)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
seconds="${1:-50}"; port="${PORT:-7880}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
if [ -n "${POPS:-}" ]; then
  "$GODOT" --headless --path . -- --single-player --mode deathmatch --probe peek-pops --rounds "$POPS" 2>/dev/null | sed -n 's/^MEDIDA //p; /^PROBE.*FAIL/p'
  exit
fi
if [ -n "${CORNERS:-}" ]; then
  "$GODOT" --headless --path . -- --single-player --mode deathmatch --probe dash-corners 2>/dev/null | sed -n 's/^MEDIDA //p; /^PROBE.*FAIL/p'
  exit
fi
logs="$(mktemp -d)"; pids=()
trap 'for p in "${pids[@]}"; do kill "$p" 2>/dev/null || true; done; rm -rf "$logs"' EXIT
for pair in $(seq "${PAIRS:-2}"); do for kind in con sin; do
  port=$((port + 1)); extra=(); [ $kind = con ] || extra=(--no-dash)
  common=(--port "$port" --sandbox --sim-rtt "${RTT:-100}" --sim-jitter 5 --sim-loss "${LOSS:-0.02}" --mode deathmatch --map "${MAP:-warehouse}" --seconds "$seconds" --main machine_gun "${extra[@]}")
  "$GODOT" --headless --path . -- --server --min-players 2 --probe peek-server "${common[@]}" >"$logs/$pair$kind-s" 2>&1 & pids+=($!)
  sleep 0.7
  for n in 1 2; do "$GODOT" --headless --path . -- --connect 127.0.0.1 --probe peek "${common[@]}" >"$logs/$pair$kind-$n" 2>&1 & pids+=($!); done
done; done
failed=0
for p in "${pids[@]}"; do wait "$p" || failed=1; done
grep -h '^ASOMARSE en' "$logs"/* | sort -u
cat "$logs"/* | awk '$1 == "ASOMARSE" && $2 != "en" { n[$2] += $3; b[$2] += $4; a[$2] += $5; for (i = 6; i <= NF; i++) { c[$2, $i]++; if ($i > l[$2]) l[$2] = $i } }
  function share(k, p,   s, i) { for (i = 0; i <= l[k]; i++) { s += c[k, i]; if (s >= p * a[k]) return i * 1000 / 60 } }
  END { for (k in n) printf "%s: %d veces; por vez, %.2f balas antes de estar a cubierto en su pantalla y %.2f después (%.2f en total); esas llegan %.0f ms tarde (valor central), nueve de cada diez antes de %.0f y la peor a los %.0f\n", k, n[k], b[k] / n[k], a[k] / n[k], (a[k] + b[k]) / n[k], share(k, 0.5), share(k, 0.9), l[k] * 1000 / 60 }'
grep -h '^RESULT rtt' "$logs"/* | grep -oE 'corrections=[^)]*\)|leaks=[0-9]+|dashes=[0-9]+' | paste -sd' ' -
if for f in "$logs"/*; do sed '/^PROBE.*: OK/q' "$f"; done | grep -E '^(ERROR|SCRIPT ERROR|FUGA)|Exception|FAIL' | grep -v 'max channels: 0' | sort | uniq -c | head; then failed=1; fi
exit $failed
