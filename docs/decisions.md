# ZombieBox - Decisiones de Diseño y Arquitectura

Qué se ha decidido, por qué y qué haría cambiarlo. Si otro documento contradice a este, manda este.

---

## D1. Todas las armas del MVP disparan proyectiles

**Decisión** ([#9](https://github.com/rubenhig/ZombieBox/issues/9)): balas visibles que viajan y se pueden esquivar. No hay impactos instantáneos (hitscan).

**Por qué**: en top-down se ve venir la bala, y esquivarla es parte del juego. Además, disparar anticipando el movimiento premia la puntería.

**Cómo funciona en red**

| Quién | Qué hace |
|-------|----------|
| Cliente que dispara | Muestra al instante su bala, el fogonazo y el sonido. No decide impactos |
| Servidor | Valida vida, cadencia y arma. Simula la bala real y decide los impactos |
| Resto de clientes | Reciben el disparo (origen, dirección, tick) y simulan la bala en local, sin recibir su posición cada tick |

**Compensación**: el disparo indica el tick en que se hizo y el tick de los rivales que se veía en pantalla. La diferencia es el retraso de visión del tirador. El servidor comprueba la bala contra las posiciones de los rivales con ese retraso, limitado a **12 ticks (200 ms)**. Las paredes no se rebobinan, porque no se mueven.

**Riesgo conocido**: compensar durante todo el vuelo favorece al tirador, y quien esquiva puede recibir una bala que en su pantalla falló. La prueba de netcode ([#48](https://github.com/rubenhig/ZombieBox/issues/48)) compara dos variantes: retraso constante y retraso que se reduce durante el vuelo.

---

## D2. Visión de 360 grados, impuesta por el servidor

**Decisión** ([#47](https://github.com/rubenhig/ZombieBox/issues/47)): ves en todas direcciones lo que no tape una pared. Lo tapado se oscurece: el terreno se reconoce y los rivales no aparecen.

| Pregunta | Respuesta |
|----------|-----------|
| ¿Cono de visión? | No en el MVP. Haría el juego más lento |
| ¿Visión de equipo? | Compartida, cuando existan equipos |
| ¿Y en Zombies? | Misma regla, con visión compartida entre compañeros |
| ¿Las balas se ven en la sombra? | No. Aparecen al entrar en tu zona visible |
| ¿Qué se oye? | Disparos siempre, con posición aproximada. Pasos solo de cerca |

**Trampas**: el servidor **no envía** la posición de rivales ocultos. Si solo los tapara el cliente, un programa externo podría mostrarlos.

**Sin apariciones bruscas**: el servidor da por visible a un rival un poco antes de que asome, con un margen de unos 150 ms de movimiento. El cliente decide el momento exacto de dibujarlo. Al reaparecer se vacía su historial de interpolación, para que no se deslice desde el último sitio donde se le vio.

**Coste**: con 8 jugadores son 28 parejas, unas pocas líneas de visión por pareja y tick. Asumible.

---

## D3. Movimiento y disparos con mensajes propios

**Decisión** (base para [#10](https://github.com/rubenhig/ZombieBox/issues/10), a confirmar en la prueba de netcode): `MultiplayerSynchronizer` y `MultiplayerSpawner` se quedan para lo que cambia poco. Lo que ocurre cada tick usa mensajes propios.

| Dato | Mecanismo |
|------|-----------|
| Inputs | Mensaje no fiable cada tick, con los últimos inputs repetidos para tolerar pérdidas |
| Posición, velocidad y apuntado | Snapshot no fiable por jugador, filtrado por lo que puede ver |
| Disparos, daño y muertes | Mensaje fiable |
| Vida propia, marcador, tiempo y estado de partida | Sincronización de Godot |

**Por qué**: la sincronización automática no garantiza un input por tick, que es lo que necesita la predicción, ni permite un snapshot distinto por jugador con su último input confirmado.

---

## D4. Reglas de modo separadas de la sesión

**Decisión** ([#11](https://github.com/rubenhig/ZombieBox/issues/11)):

- **SessionSystem** gestiona conexiones, carga del mapa y ciclo sala → partida → resultados → revancha. No sabe a qué se juega.
- **GameMode** (clase base) define las reglas: inicio, respawn, puntuación, quién puede dañar a quién y cuándo termina. `DeathmatchMode` y `ZombiesMode` la implementan.
- El servidor elige modo con `--mode deathmatch`. `WaveSystem` pasa a pertenecer a `ZombiesMode`.

**Armas**: cada arma es un recurso `WeaponData` con sus valores. Un único componente `WeaponHolder` dispara cualquiera. Solo se escribe código para un arma cuando se comporta de forma realmente distinta. Sustituye a la idea de una clase `IWeapon` por arma.

**Daño**: se aplica siempre a través de `DamageInfo` (cantidad, atacante, arma, posición). El modo decide si es válido según los equipos. Las bajas se cuentan al morir la víctima, no al impactar.

**Equipos**: cada jugador tiene un identificador de equipo desde el principio. En Deathmatch, cada uno es el suyo.

---

## D5. Valores de partida y dónde viven

**Decisión** ([#8](https://github.com/rubenhig/ZombieBox/issues/8)): los valores viven en recursos `.tres` editables, no en el código. Manda el servidor.

La vida pasa a una escala de **100**. Con 3 puntos no se puede diferenciar armas: la metralleta sería siempre mejor o siempre peor. En Zombies, "un corazón" equivale a 34.

| Jugador | Valor |
|---|---|
| Vida | 100, sin regeneración |
| Velocidad | 300 px/s |
| Colisión | Círculo de 20 px de radio (la cápsula actual es mucho mayor que el dibujo) |

| Arma | Daño | Cadencia | Bala | Dispersión | Mata en |
|------|------|----------|------|------------|---------|
| Pistola | 34 | 4 por segundo | 900 px/s | Ninguna | 3 impactos, 0,5 s |
| Metralleta | 13 | 9 por segundo, automática | 800 px/s | 5 grados | 8 impactos, 0,8 s |

La pistola premia la puntería; la metralleta perdona fallos. Munición infinita y sin recarga en el MVP.

| Deathmatch | Valor |
|---|---|
| Final | 5 minutos o 15 bajas |
| Reaparición | 3 s, en el punto más alejado de los rivales |
| Invulnerabilidad | 2 s, o hasta disparar |

Los números de Zombies se fijan en [#7](https://github.com/rubenhig/ZombieBox/issues/7), cuando le toque.
