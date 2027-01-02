# Flujo de pantallas

```
Entrar ──> Inicio ──crear, código, lista o invitación──> Sala ──empezar──> Partida ──> Resultados
   │                                                       ^                 │              │
   │                                                       └───Esc > Volver──┴──────────────┘
   └──sin conexión──> Zombies en solitario
```

Para ver las pantallas: `tools/menus.sh carpeta` (todos los menús, sin partida), `tools/screens.sh` y `tools/online.sh carpeta`. Si se vuelve al menú por un error, dice el motivo.

| Pantalla | Qué muestra |
|---|---|
| **Entrar** | Correo y contraseña, crear cuenta o Google, que abre el navegador y la primera vez pide un nombre. La sesión se recuerda |
| **Sin conexión** | Practicar con bots, Zombies en solitario, personalizar, logros y ajustes |
| **Inicio** | Crear sala, unirse con código, salas abiertas, tu personaje y tus números, y los amigos |
| **Sala** | Un monitor por jugador, equipos, ajustes que cambia quien la lleva, chat y amigos a los que invitar |
| **Ajustes** | Volumen, pantalla completa, cámara y zoom, teclas y cerrar sesión. Se abre también desde la pausa |
| **Personalizar** | Personaje, arma principal y aparatos en 3D, y la ficha de lo que se señala. La pistola va siempre. Se abre desde el inicio, la sala y la pausa, y se recuerda |
| **Espera** | El manual, con lo justo para jugar, y "Entrando en la partida…"; después, cuántos faltan y quién está. Personalizar y cancelar |
| **Partida** | Arriba, el marcador: lo tuyo en azul, el reloj y lo del rival en rojo, y debajo las banderas, las zonas o cuántos quedan. Las últimas cuatro bajas a la derecha, con las tuyas enmarcadas. Abajo, la vida, los aparatos con su tecla y lo que les falta, y el arma con sus balas. En Zombies, puntos, oleada y bajas. Lo que pasa se dice bajo el marcador (ver Momentos) |
| **Muerte** | Abajo en el centro: quién, con qué arma, por qué no lo viste venir (a través del humo, fuera de la caja) y cuánto falta para volver |
| **Clasificación** (Tab) | Lo que cuenta en el modo, por equipos si los hay |
| **Pausa** (Esc) | Seguir, ajustes, silenciar las marcas de un compañero o salir. En línea la partida no se detiene |
| **Resultados** | Primero, en grande, victoria, derrota o empate y con qué se ha decidido. A los dos segundos, la clasificación con las mejores medallas de cada uno, tus mejores jugadas, y Volver a la sala. En un servidor suelto, Revancha y Salir |

## Momentos

Lo que se ve y se oye cuando pasa algo, todo a la vez y cuando lo confirma el servidor. Está en `scripts/Moments/`; `tools/moments.sh carpeta` graba un vídeo con sonido de cada uno.

| Qué | Cómo se nota |
|---|---|
| Una baja | Cae hacia donde iba la bala, más con escopeta o explosión; empujón de cámara, aspa roja, golpe grave y una nota que sube con cada baja sin morir. Su nombre, menos de un segundo |
| Varias seguidas | Además, cómo se llama la jugada, y una aspa mayor. La medalla, si la hay, encima |
| La que cierra la ronda o la partida | Un golpe más largo, y el final dice que ha sido la tuya |
| Bandera, zona, ronda u oleada | Un aviso bajo el marcador, de uno en uno: lo importante pasa delante y lo viejo se descarta (`MomentQueue`) |
| Te dan | El borde, en rojo, y de qué lado solo si ya lo sabías |
| Un zombi | Un golpe corto y nada escrito. Los grandes y la oleada superada, algo más |

Nada tapa a un rival ni la mirilla: el aviso que tuviera uno debajo se vuelve casi transparente, y las placas de los bordes se aclaran.

## Reglas

- **No revelar posiciones**: la interfaz no indica dónde está un rival oculto. El aviso de muertes dice quién y con qué, nunca dónde.
- **No tapar el ratón**: lo que se ve mientras se juega ignora el ratón; si no, no se podría disparar. Lo comprueba la integración.
- **Errores en cristiano**: servidor lleno, no responde, versión distinta y conexión perdida.
- **Sin direcciones**: quien juega nunca ve ni escribe una IP, un puerto o un servidor. Solo se entra desde una sala. Los servidores sueltos (`--connect`) son para desarrollar.
- El estilo y sus reglas: [dirección de arte](art-direction.md).
