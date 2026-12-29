# Se incluye con "source": deja en GODOT la ruta del binario.
GODOT="${GODOT:-$(command -v godot || true)}"
if [ -z "$GODOT" ]; then
  for app in /Applications/Godot_mono.app "$HOME/Downloads/Godot_mono.app"; do
    [ -x "$app/Contents/MacOS/Godot" ] && GODOT="$app/Contents/MacOS/Godot" && break
  done
fi
[ -n "$GODOT" ] || { echo "No se encuentra Godot. Define GODOT=/ruta/a/godot"; exit 1; }
