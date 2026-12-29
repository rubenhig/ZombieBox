#!/usr/bin/env bash
# Compila el proyecto y ejecuta los tests de GdUnit4 sin interfaz.
# Uso: tools/test.sh [ruta de tests]   (GODOT=/ruta/a/godot para elegir binario)
set -euo pipefail
cd "$(dirname "$0")/.."

GODOT="${GODOT:-$(command -v godot || true)}"
if [ -z "$GODOT" ]; then
  for app in /Applications/Godot_mono.app "$HOME/Downloads/Godot_mono.app"; do
    [ -x "$app/Contents/MacOS/Godot" ] && GODOT="$app/Contents/MacOS/Godot" && break
  done
fi
[ -n "$GODOT" ] || { echo "No se encuentra Godot. Define GODOT=/ruta/a/godot"; exit 1; }

dotnet build --nologo -v quiet
[ -d .godot/imported ] || "$GODOT" --headless --path . --import

log="$(mktemp)"
trap 'rm -f "$log"' EXIT
"$GODOT" --headless --path . -s addons/gdUnit4/bin/GdUnitCmdTool.gd \
  -a "${1:-test/}" --ignoreHeadlessMode 2>&1 | tee "$log"

# Que no haya tests no puede contar como éxito.
if ! grep -E 'Overall Summary' "$log" | grep -qE '[1-9][0-9]* test cases'; then
  echo "ERROR: no se ha ejecutado ningún test"
  exit 1
fi
