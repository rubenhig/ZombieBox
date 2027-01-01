# Guía visual provisional

Para el MVP. El estilo definitivo se decide en M9. Para ver el resultado: `tools/screens.sh`.

**Orden de lectura**: primero los personajes y las balas, luego las paredes, y al final el suelo.

| Elemento | Cómo se ve |
|---|---|
| Suelo | Madera apagada: es fondo y no debe competir |
| Paredes | Azul grisáceo con borde claro, siempre visibles, por encima de la niebla |
| Zona sin visión | Oscura; el suelo se intuye. El borde es nítido tras una pared y difuminado a los lados de la mirada |
| Jugadores | Un personaje distinto cada uno, con sombra. Los rivales llevan su nombre: no se depende solo del color |
| Balas | Amarillo con borde oscuro |
| Daño y muerte | Rojo: destello, salpicadura, bordes de la pantalla, arco hacia el origen del disparo y cuerpo en el suelo 10 s |
| Interfaz | Oscura, con ámbar para lo principal y lo elegido, y rojo para el peligro. Cantos rectos, títulos en mayúsculas gruesas (`scripts/UI/Ui.cs`) |
| Menú | De fondo, el juego: tu personaje a oscuras con una linterna que da sombras, y zombies que llegan. El centro se deja libre |

**Mirilla**: su abertura es la dispersión real del arma, así que se ve que correr hace fallar y que al pararse tarda 200 ms en cerrarse.

**Reglas**: los efectos no mueven al personaje ni sus colisiones, y ninguno aparece donde el jugador no ve.

## Recursos

| Recurso | Origen | Licencia |
|---|---|---|
| Personajes y suelo | [Top-down Shooter, de Kenney](https://kenney.nl) (`kenney_top-down-shooter/`) | CC0 |
| Retratos grandes | Los mismos personajes, sacados de su versión vectorial | CC0 |
| Sonidos | Generados con `tools/make_sounds.py` | Propios |
| Efectos, mirilla e interfaz | Dibujados por código | Propios |
