#!/usr/bin/env bash
# Hasta dónde llegan los bots en Zombies y cómo es cada oleada (~1 min). Partidas enteras en un solo proceso,
# sin red y a toda velocidad: cada tick sigue siendo de 1/60 s, aunque se dibujen menos frames. Los bots no son personas: sirve para
# comparar un cambio con lo de antes, no para saber si es divertido.
# Uso: tools/zombies-measure.sh [jugadores, 2] [partidas, 3]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
"$GODOT" --headless --fixed-fps 10 --path . -- --single-player --mode zombies --bots "${1:-2}" --rounds "${2:-3}" --probe z-measure 2>&1 \
  | grep -E '^(MEDIDA|PROBE.*FAIL|ERROR|SCRIPT ERROR)|Exception' | sed 's/^MEDIDA //'
