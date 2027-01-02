# Dirección de arte: interfaz

Dos estilos que conviven sobre la misma mesa:

- **Sala de control**, para los menús: una mesa con monitores, un expediente, papeles y teclas con relieve.
- **Manual del sujeto**, para lo que explica algo: la espera y la carga, los avisos de controles, la lista de teclas y la ficha de cada arma y aparato. Es una hoja de instrucciones dejada sobre la mesa.

## Dónde está

| Archivo (`scripts/UI/`) | Qué decide |
|---|---|
| `Look.cs` | **Todo el aspecto**: colores, letras, formas y un tema por superficie. Cambiar de estilo es cambiar este archivo |
| `Ui.cs` | Las piezas corrientes: textos, teclas, papeles, carpeta, tablero, listas |
| `Pieces.cs` | Las que llevan dibujo propio: monitor, sello, foto pegada, código, casillas, tecla dibujada |
| `Plates.cs` | Las de encima de la partida: placa, número, equipo, aviso |
| `Studio.cs` | El personaje en 3D dentro de un monitor (`Studio`) y las fotos de armas, aparatos y cabezas (`Photos`) |
| `assets/ui/` | Sombreadores de la mesa, el tubo, el cristal y el sello gastado |

Una pantalla no elige colores ni letras: pide una pieza y un tono (`Tone.Title`, `Tone.Quiet`, `Tone.Alert`…). El tono vale sobre cualquier superficie (`Surface`).

## Reglas

1. **Lo vivo va en un monitor** (personajes, jugadores, salas abiertas); **lo escrito, en papel** (datos, opciones); **lo que se pulsa es una tecla con relieve**.
2. **Ámbar encendido solo en la acción principal.** Una por pantalla.
3. **Nada depende solo del color**: lo elegido lleva además un aspa, los equipos su nombre, lo conseguido su sello y las luces una palabra al lado.
4. **Una broma por pantalla**, en un sello o al pie de un monitor, y nunca en lugar de un dato. Nada de números ni nombres inventados.
5. **Letras**: Barlow Condensed para casi todo, B612 Mono para lo escrito a máquina, VT323 en los monitores (nunca por debajo de 28) y Overpass en el manual. Ningún texto de menú por debajo de 18.
6. **El foco del teclado se ve siempre**: un doble marco, claro y oscuro (`Ring`). Con Tab se llega a todo.
7. **Las teclas del juego se sacan de `KeyMap`**, con su nombre. Nunca escritas a mano.
8. **Encima de la partida**, placas opacas sin material ni brillos, y nada que capture el ratón.
9. **Gasto**: un solo visor 3D, pequeño, a 30 imágenes por segundo y parado si no se ve. Abrir una pantalla encima esconde la de debajo. Las fotos se hacen una vez y se guardan.

Las páginas miden siempre 1920 x 1080 y se escalan: en una pantalla más ancha quedan franjas a los lados. Para verlas todas, con aviso de lo que se corta o se sale: `tools/menus.sh carpeta` (`SIZE=1920x1080`).
