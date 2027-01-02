#!/usr/bin/env bash
# Cuántos aparatos lanzan los bots, cuánto humo hay, cuánto mapa se pisa y si alguien se atasca, en cada modo
# (~1 min; MAP=street cambia el mapa). Partidas enteras, sin red y a toda
# velocidad. Falla si alguien recupera un aparato antes de tiempo. Los bots no son personas: sirve para comparar.
# Uso: tools/gadgets-measure.sh [jugadores, 8] [partidas, 2] [modos…]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
players="${1:-8}"; matches="${2:-2}"; shift $(($# > 2 ? 2 : $#))
modes=("$@"); [ $# -gt 0 ] || modes=(deathmatch teams kill-confirmed domination capture-flag last-standing)
for mode in "${modes[@]}"; do
  while [ "$(jobs -rp | wc -l)" -ge 3 ]; do wait -n; done # el ordenador se comparte
  "$GODOT" --headless --fixed-fps 10 --path . -- --single-player --mode "$mode" --map "${MAP:-warehouse}" --bots "$players" --rounds "$matches" --probe g-measure 2>&1 \
    | grep -E '^(MEDIDA|PROBE.*FAIL|ERROR|SCRIPT ERROR|FUGA)|Exception' | sed 's/^MEDIDA //' &
done
wait
