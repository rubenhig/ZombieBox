#!/usr/bin/env bash
# Una foto de cada menú, sin backend ni partida, y avisa de lo que se corta o se sale (~25 s).
# Uso: tools/menus.sh [carpeta]   (SIZE=1920x1080; ONLY=sala,inicio para unas pocas; NO_BUILD=1 si ya está compilado)
set -euo pipefail
cd "$(dirname "$0")/.."
source tools/godot-path.sh
out="${1:-$(mktemp -d)}"
mkdir -p "$out"
[ -n "${NO_BUILD:-}" ] || dotnet build --nologo -v quiet
code=0
"$GODOT" --audio-driver Dummy --path . --windowed --resolution "${SIZE:-1280x720}" -- --probe menus --port "${PORT:-7797}" --playtest-dir "$out" >"$out/log.txt" 2>&1 || code=$?
grep -E '^MENUS|^PROBE|ERROR|Exception|^   at .*scripts' "$out/log.txt" | head -60 || true
exit $code
