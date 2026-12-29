# ZombieBox - Roadmap

El detalle y el estado viven en las [issues](https://github.com/rubenhig/ZombieBox/issues), las [issues del backend](https://github.com/rubenhig/ZombieBox-backend/issues) y el [tablero](https://github.com/users/rubenhig/projects/2) (privado). Este documento solo fija los hitos y su orden, y sustituye a las antiguas "fases" de otros documentos.

| Hito | Resultado | Depende de |
|------|-----------|------------|
| M0 · Base segura | Todo en GitHub y CI mínima | - |
| M1 · Revisión de diseño y arquitectura | Decisiones cerradas y backlog replanificado | M0 |
| M2 · Base funcional cerrada | Partida básica sin fallos conocidos | M1 |
| M3 · Netcode I | Predicción e interpolación medidas con latencia | M2 |
| M4 · Primera versión divertida | Partida corta probada con amigos | M2, M3 |
| M5 · MVP cooperativo | Contenido completo del MVP | M4 |
| M6 · PvP y compensación de lag | Deathmatch con disparos justos | M3, M4 |
| M7 · Backend y servidores | Login, matchmaking y servidores bajo demanda | M1, M4 |
| M8 · Profundidad y pulido | Metaprogresión, arte y audio | M5, M7 |

De M4 en adelante el orden y el alcance son provisionales: los fija M1, empezando por decidir si el modo principal es PvP o Endless.

## Forma de trabajar

1. Se coge una issue de la columna **Lista**: no tiene bloqueos.
2. Una rama y una PR a `develop` por issue, con `Closes #N`.
3. Al cerrarla, las issues que quedan sin bloqueos pasan de **Backlog** a **Lista**.
4. Las issues con etiqueta `decisión` terminan con la decisión escrita en el GDD o en la arquitectura.
