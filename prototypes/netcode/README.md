# Prototipo de netcode

Desechable: se elimina cuando el netcode real esté en el juego. Resultados en [decisions.md](../../docs/decisions.md) (D1 y D3).

- **Jugar contra un bot**: `prototypes/netcode/play.sh 100` (el número es la latencia en ms). WASD, ratón y click o espacio. Tú eres el azul.
- **Medir con dos bots**: `GODOT=/ruta/a/godot prototypes/netcode/run.sh 7801 38 --rtt 100 --jitter 5 --loss 0.02 --cap 18`
