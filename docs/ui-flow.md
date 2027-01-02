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
| **Ajustes** | Volumen, pantalla completa, teclas y cerrar sesión. Se abre también desde la pausa |
| **Personalizar** | Personaje, arma principal y aparatos en 3D, y la ficha de lo que se señala. La pistola va siempre. Se abre desde el inicio, la sala y la pausa, y se recuerda |
| **Espera** | El manual, con lo justo para jugar, y "Entrando en la partida…"; después, cuántos faltan y quién está. Personalizar y cancelar |
| **Partida** | Vida, arma y balas, tiempo, puesto y bajas, las muertes de los últimos 5 s y, encima del personaje, las medallas que ganas, de una en una y dos por baja como mucho. La primera vez explican por qué |
| **Muerte** | Quién te ha matado, por qué no lo viste venir (a través del humo, fuera de la caja) y cuánto falta para volver |
| **Marcador** (Tab) | Bajas y muertes de todos |
| **Pausa** (Esc) | Seguir, ajustes, silenciar las marcas de un compañero o salir. En línea la partida no se detiene |
| **Resultados** | Ganador o empate, marcador con las mejores medallas de cada uno, todas las tuyas, y Volver a la sala. En un servidor suelto, Revancha y Salir |

## Reglas

- **No revelar posiciones**: la interfaz no indica dónde está un rival oculto. El aviso de muertes dice quién y con qué, nunca dónde.
- **No tapar el ratón**: lo que se ve mientras se juega ignora el ratón; si no, no se podría disparar. Lo comprueba la integración.
- **Errores en cristiano**: servidor lleno, no responde, versión distinta y conexión perdida.
- **Sin direcciones**: quien juega nunca ve ni escribe una IP, un puerto o un servidor. Solo se entra desde una sala. Los servidores sueltos (`--connect`) son para desarrollar.
- El estilo y sus reglas: [dirección de arte](art-direction.md).
