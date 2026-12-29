#!/usr/bin/env bash
# Juega un Deathmatch contra bots en este ordenador.
# F2 abre el panel de ajuste. Cada partida deja un resumen en playtests/.
# Uso: tools/play.sh [latencia en ms, 0 por defecto] [bots, 3 por defecto]
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
rtt="${1:-0}"; bots="${2:-3}"; port="${PORT:-7870}"
net=(--port "$port")
[ "$rtt" = 0 ] || net+=(--sim-rtt "$rtt" --sim-jitter 5 --sim-loss 0.02)

dotnet build --nologo -v quiet
trap 'kill $(jobs -p) 2>/dev/null || true' EXIT
"$GODOT" --headless --path . -- --server --min-players "$((bots + 1))" --tuning --match-log "${net[@]}" >/dev/null 2>&1 &
sleep 1.5
for _ in $(seq "$bots"); do "$GODOT" --headless --path . -- --connect 127.0.0.1 --bot "${net[@]}" >/dev/null 2>&1 & done
"$GODOT" --path . -- --connect 127.0.0.1 "${net[@]}" ${PLAY_ARGS:-} 2>&1 | grep -E 'ERROR|Exception' || true
