#!/usr/bin/env bash
# Vídeos con sonido de cada momento de la partida: bajas, racha, muerte, final, bandera, zona, ronda y oleada.
# Uso: tools/moments.sh carpeta [modo…]   (NO_BUILD=1 si ya está compilado; SIZE=1280x720; más que la pantalla no cabe; MAP=patio)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="$1"; shift; mkdir -p "$out"; out="$(cd "$out" && pwd)"
[ $# -gt 0 ] || set -- teams deathmatch capture-flag domination last-standing zombies
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
code=0
for mode in "$@"; do
  bots=6; map="${MAP:-warehouse}"; [ "$mode" = zombies ] && bots=0 && map="${MAP:-laboratory}"
  timeout 900 "$GODOT" --path . --windowed --resolution "${SIZE:-1600x900}" --write-movie "$out/$mode.avi" --fixed-fps 30 -- \
    --single-player --mode "$mode" --map "$map" --bots $bots --rounds 3 --probe moments --view3d --quality 0 --playtest-dir "$out" >"$out/$mode.txt" 2>&1 || { code=1; echo "$mode: ha fallado"; }
  grep -E 'PROBE|MOMENT |ERROR|Exception' "$out/$mode.txt" | grep -v "MomentFilm" | head -40 || true
  ffmpeg -y -loglevel error -i "$out/$mode.avi" -vf "crop=trunc(iw/2)*2:trunc(ih/2)*2" -c:v libx264 -crf 20 -pix_fmt yuv420p -c:a aac -b:a 192k "$out/$mode.mp4" && rm "$out/$mode.avi"
done
exit $code
