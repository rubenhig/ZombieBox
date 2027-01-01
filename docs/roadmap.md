# ZombieBox - Roadmap

El detalle y el estado viven en las [issues](https://github.com/rubenhig/ZombieBox/issues), las [issues del backend](https://github.com/rubenhig/ZombieBox-backend/issues) y el [tablero](https://github.com/users/rubenhig/projects/2) (privado). Este documento solo fija los hitos y su orden, y sustituye a las antiguas "fases" de otros documentos.

| Hito | Resultado | Depende de |
|------|-----------|------------|
| M0 · Base segura | Todo en GitHub y CI mínima | - |
| M1 · Revisión de diseño y arquitectura | Decisiones cerradas y backlog replanificado | M0 |
| M2 · Base funcional cerrada | Partida básica sin fallos conocidos | M1 |
| M3 · Netcode I | Predicción e interpolación medidas con latencia | M2 |
| M4 · Deathmatch mínimo | Un modo PvP divertido y justo, probado con amigos | M2, M3 |
| M5 · Multijugador táctico | Último en pie con aparatos, partidas por equipos, mapas y sorteo de modo | M4 jugable |
| M6 · Zombies: primera versión | Economía, puerta y revivir, probados con amigos | M5 |
| M7 · Más contenido | Zombies completo y mando | M6 |
| M8 · Backend y servidores | Cuentas, amigos, salas y servidores bajo demanda. Se adelantó el 30-12-2026 | M1, M5 |
| M9 · Profundidad y pulido | Metaprogresión, arte y audio. Repartido entre M11 y M13 | M7, M8 |
| M10 · Jugabilidad: aparatos y controles | Aparatos con los que se piensa. Hechos el humo, la cegadora y la cámara; sigue llevarlos a Zombies ([#137](https://github.com/rubenhig/ZombieBox/issues/137)) | M5 |
| M11 · Gráficos 3D y kit de arte | Vista 3D desde arriba con las reglas en 2D, y recursos definitivos | Elegir estilo ([#150](https://github.com/rubenhig/ZombieBox/issues/150)) |
| M12 · Entorno: Zombies, mapas y modos | Zombies con ritmo, mapas con los que se interactúa y modos para amigos | M10 en parte |
| M13 · Motivos para volver | Identidad, historia con los amigos, medallas y maestría | M10 |

## Definición del MVP

El MVP es el final de **M4**: un grupo de 2 a 8 amigos descarga el juego, entra a un servidor por internet y juega partidas de Deathmatch que se sienten justas y dan ganas de repetir.

**Incluye**

- Menú, conexión por IP, nombre de jugador, sala de espera, partida, resultados y revancha.
- Un mapa, pistola y metralleta, respawn, marcador y niebla de guerra.
- Predicción, interpolación y compensación de lag.
- Aspecto coherente, aunque provisional: personajes distinguibles, animaciones básicas, efectos y sonido.
- Builds para Windows y macOS, y servidor dedicado en Docker.

**No incluye**: Zombies (llegan después, en M6), backend, cuentas, matchmaking, equipos, mando, móvil ni arte definitivo.

**Está terminado cuando**

1. Una partida completa con 8 clientes automáticos acaba sin errores.
2. Con 100 ms de latencia y 2 % de pérdida, el movimiento propio es inmediato y los disparos cumplen el margen fijado en la prueba de netcode.
3. Los clientes no reciben la posición de rivales ocultos ([D2](./decisions.md)).
4. Las builds arrancan y se conectan a un servidor remoto.
5. Se ha probado con amigos. Este punto no se puede automatizar.

## Decisiones tomadas

- **Varios modos sobre una base común.** Primero Deathmatch, después el multijugador táctico y luego Zombies.
- **Netcode diseñado para PvP** desde el principio, con hasta 8 jugadores.
- **PC con juego cruzado** entre Windows, macOS y Linux. Móvil se evalúa después del Deathmatch.
- **Godot y C#, confirmado.** La [prueba de netcode](https://github.com/rubenhig/ZombieBox/issues/48) confirmó entre el 98 y el 100 % de los impactos con 50, 100 y 150 ms, sin correcciones apreciables, y el 29 de diciembre de 2026 se probó jugando con 100 ms con buen resultado. No se valora Unity.

De M6 en adelante el alcance es provisional. Desde enero de 2027 se trabaja en M10, M11 y M12 a la vez, con varios agentes, cada uno en su rama.

## Forma de trabajar

Claude avanza de forma autónoma, issue a issue, hasta completar el MVP.

1. Se coge la siguiente issue de **Lista**. Si es demasiado grande o ambigua, se divide o se concreta antes de empezar.
2. Una rama y una PR a `develop` por issue, con `Closes #N` y la prueba de que cada criterio se cumple. Si varias issues tocan el mismo código y se comprueban con la misma prueba, comparten PR.
3. La PR se deja con fusión automática (`gh pr merge --auto --merge`): entra sola si la CI pasa. Antes se ha comprobado ejecutando el juego, con servidor y clientes cuando afecte a la red.
4. Las decisiones se toman según el GDD y se escriben en él o en la arquitectura, con el motivo.
5. Los fallos que aparezcan por el camino se arreglan o se registran como issue.
6. Para que un cambio llegue a los jugadores se sube `config/version` en la misma PR: al entrar en `develop` se publica solo (ver docker/README.md).

**Se consulta antes de**: gastar dinero o crear cuentas, cambiar de motor, cambiar la visión del GDD o el alcance del MVP y borrar algo que no se pueda recuperar.
