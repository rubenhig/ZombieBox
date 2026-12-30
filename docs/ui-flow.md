# Flujo de pantallas

```
Menú ──Jugar online──> Sala ──hay jugadores──> Partida ──fin──> Resultados
  ^                     │                       │  ^               │   │
  │<──Cancelar o error──┘                       │  └───Revancha────┘   │
  │<──Esc > Salir, o se pierde la conexión──────┘                      │
  └<──Salir al menú────────────────────────────────────────────────────┘
```

Para ver todas las pantallas: `tools/screens.sh`.

| Pantalla | Qué muestra |
|---|---|
| **Menú** | Nombre, dirección y puerto, que se recuerdan. Si se vuelve por un error, el motivo |
| **Personalizar** | Personaje, dos armas y dos objetos. Se abre desde el menú, la sala y la pausa, y se recuerda |
| **Sala** | "Conectando a…" y después cuántos faltan y quién está. Cancelar |
| **Partida** | Vida, arma y balas, tiempo, puesto y bajas, y las muertes de los últimos 5 s |
| **Muerte** | Quién te ha matado y cuánto falta para volver |
| **Marcador** (Tab) | Bajas y muertes de todos |
| **Pausa** (Esc) | Seguir o salir. En línea la partida no se detiene |
| **Resultados** | Ganador o empate, marcador, Revancha y Salir |

## Reglas

- **No revelar posiciones**: la interfaz no indica dónde está un rival oculto. El aviso de muertes dice quién y con qué, nunca dónde.
- **No tapar el ratón**: lo que se ve mientras se juega ignora el ratón; si no, no se podría disparar. Lo comprueba la integración.
- **Errores en cristiano**: servidor lleno, no responde, dirección que no existe, puerto no válido y conexión perdida.
- El estilo es provisional y vive en `scripts/UI/Ui.cs`.
