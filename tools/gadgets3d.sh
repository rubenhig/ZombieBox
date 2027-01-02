#!/usr/bin/env bash
# Imágenes a 1920x1080 de los aparatos en 3D (apuntar, pared, vuelo, humo por fuera y por dentro) y lo que cuestan seis nubes (~30 s).
# Uso: tools/gadgets3d.sh [carpeta]   (NO_BUILD=1 si ya está compilado; MAP=patio cambia el mapa; PROBE=tricks3d, la cegadora y la cámara, ~2 min, o con MODE=capture-flag, lo de los compañeros;
# PROBE=guns3d MAIN=silenced, las armas; PROBE=dash3d, el impulso)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="${1:-$(mktemp -d)}"; mkdir -p "$out"; out="$(cd "$out" && pwd)"; port="${PORT:-7990}"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
push=(--bot-push); [ "${PROBE:-}" != dash3d ] || push=() # empujando no se cubren
trap 'kill $(jobs -p) 2>/dev/null || true' EXIT
"$GODOT" --headless --path . -- --server --mode "${MODE:-deathmatch}" --map "${MAP:-warehouse}" --sandbox --match-seconds 1800 --gadgets 15 --bots "${BOTS:-6}" "${push[@]}" --min-players 1 --port "$port" >"$out/server.txt" 2>&1 &
sleep 1.5
code=0
timeout 400 "$GODOT" --audio-driver Dummy --path . --windowed --resolution 1920x1080 -- --probe "${PROBE:-gadgets3d}" --view3d ${MAIN:+--main "$MAIN"} --connect 127.0.0.1 --port "$port" --playtest-dir "$out" >"$out/log.txt" 2>&1 || code=$?
grep -E 'PROBE|GUNS|GADGETS|TRICKS|FUGA|OFFSCREEN|ERROR|Exception' "$out/log.txt" | sort | uniq -c | head -20 || true
exit $code
