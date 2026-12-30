# Flujo de pantallas

```
Entrar ──> Inicio ──crear, código, lista o invitación──> Sala ──empezar──> Partida ──> Resultados
   │                                                       ^                 │              │
   │                                                       └───Esc > Volver──┴──────────────┘
   └──sin conexión──> Un jugador, o conexión directa a un servidor suelto (sala de espera, partida, revancha)
```

Para ver las pantallas: `tools/screens.sh` y `tools/online.sh carpeta`. Si se vuelve al menú por un error, dice el motivo.

| Pantalla | Qué muestra |
|---|---|
| **Entrar** | Correo y contraseña, o crear cuenta. La sesión se recuerda |
| **Inicio** | Crear sala, unirse con código, salas abiertas, tu personaje y tus números, y los amigos |
| **Sala** | Jugadores, equipos, ajustes que cambia quien la lleva, chat y amigos a los que invitar |
| **Conexión directa** | Nombre, dirección y puerto, que se recuerdan |
| **Personalizar** | Personaje, dos armas y dos objetos. Se abre desde el inicio, la sala y la pausa, y se recuerda |
| **Espera** | "Conectando a…" y después cuántos faltan y quién está. Cancelar |
| **Partida** | Vida, arma y balas, tiempo, puesto y bajas, y las muertes de los últimos 5 s |
| **Muerte** | Quién te ha matado y cuánto falta para volver |
| **Marcador** (Tab) | Bajas y muertes de todos |
| **Pausa** (Esc) | Seguir o salir. En línea la partida no se detiene |
| **Resultados** | Ganador o empate, marcador, y Volver a la sala. En un servidor suelto, Revancha y Salir |

## Reglas

- **No revelar posiciones**: la interfaz no indica dónde está un rival oculto. El aviso de muertes dice quién y con qué, nunca dónde.
- **No tapar el ratón**: lo que se ve mientras se juega ignora el ratón; si no, no se podría disparar. Lo comprueba la integración.
- **Errores en cristiano**: servidor lleno, no responde, dirección que no existe, puerto no válido y conexión perdida.
- El estilo es provisional y vive en `scripts/UI/Ui.cs`.
