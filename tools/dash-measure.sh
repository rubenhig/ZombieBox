#!/usr/bin/env bash
# Qué cambia con el impulso (prueba, #194) y mala red (~1 min): dos partidas iguales a la vez, en una los bots se
# cubren con el impulso y en otra corriendo. Cuenta las balas que dan a cada uno y cuántas lo hacen cuando en su
# pantalla ya se había apartado o estaba tras una pared. Sin daño, para que nadie pare de jugar.
# Uso: tools/dash-measure.sh [segundos, 50]   (MAP=warehouse, RTT=100, PLAYERS=4; NO_BUILD=1 si ya está compilado)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
seconds="${1:-50}"; players="${PLAYERS:-4}"; port="${PORT:-7860}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
logs="$(mktemp -d)"; pids=()
trap 'for p in "${pids[@]}"; do kill "$p" 2>/dev/null || true; done; rm -rf "$logs"' EXIT
for kind in con sin; do
  port=$((port + 1)); extra=(); [ $kind = con ] || extra=(--no-dash)
  common=(--port "$port" --sandbox --probe measure --sim-rtt "${RTT:-100}" --sim-jitter 5 --sim-loss 0.02 --mode deathmatch --map "${MAP:-warehouse}" "${extra[@]}")
  "$GODOT" --headless --path . -- --server --min-players "$players" "${common[@]}" --seconds "$((seconds + 6))" >"$logs/$kind-s" 2>&1 & pids+=($!)
  sleep 1
  for n in $(seq "$players"); do
    "$GODOT" --headless --path . -- --connect 127.0.0.1 --bot "${common[@]}" --seconds "$seconds" >"$logs/$kind-c$n" 2>&1 & pids+=($!)
  done
done
failed=0
for p in "${pids[@]}"; do wait "$p" || failed=1; done
for kind in con sin; do
  cat "$logs/$kind"-* | grep '^RESULT' | awk -v kind=$kind '
    { for (i = 1; i <= NF; i++) { split($i, f, "="); v = f[2] + 0
        if (/ server /) { if (f[1] == "dashes") dashes = v; if (f[1] == "hitGapAvg") gap = v; if (f[1] == "covered") covered = v; if (f[1] == "hits") hits = v }
        else if (f[1] == "woundGapAvg") gapOf = v; else if (f[1] == "wounds") w = v
        if (!/ server /) { if (f[1] == "snaps" || f[1] == "corrections" || f[1] == "leaks" || f[1] == "escapes" || f[1] == "dashes" || f[1] ~ /^wounds/) sum[f[1]] += v } }
      if (!/ server /) gaps += w * gapOf }
    END { n = sum["wounds"]; if (!n) n = 1
      printf "%s impulso: %d impulsos (%d vistos por otros), %d veces a cubierto, %d balas recibidas\n", toupper(kind), dashes, sum["dashes"], sum["escapes"], sum["wounds"]
      printf "  ya apartado en su pantalla: %d (%.1f %%); ya tras una pared: %d (%.1f %%, %.1f por cada 100 veces a cubierto); a %.0f px de media\n", sum["woundsAway"], 100 * sum["woundsAway"] / n, sum["woundsCovered"], 100 * sum["woundsCovered"] / n, 100 * sum["woundsCovered"] / (sum["escapes"] ? sum["escapes"] : 1), gaps / n
      printf "  correcciones %.2f %%, fugas %d\n", 100 * sum["corrections"] / sum["snaps"], sum["leaks"] }'
done
if for f in "$logs"/*; do sed '/^PROBE measure: OK/q' "$f"; done | grep -E '^(ERROR|SCRIPT ERROR|FUGA)|Exception|FAIL' | grep -v 'max channels: 0' | sort | uniq -c | head; then failed=1; fi
exit $failed
