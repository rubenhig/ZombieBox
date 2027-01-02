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

**Compensación**: el disparo indica el tick en que se hizo y el tick de los rivales que se veía en pantalla. La diferencia es el retraso de visión del tirador. El servidor comprueba la bala contra las posiciones de los rivales con ese retraso, constante durante todo el vuelo, limitado a **21 ticks (350 ms)** y a lo que él mismo mide de esa conexión (más abajo). Las paredes no se rebobinan, porque no se mueven.

**El cliente dice en qué tick dispara y con qué arma; el servidor solo comprueba la cadencia.** Si cada lado dedujera el disparo del gatillo, perder un paquete los desfasaría mientras se mantuviera pulsado: al medirlo en el juego, los impactos confirmados bajaron hasta el 34 %.

**Resultado en el juego** (`tools/netcode-bench.sh`, tres bots por latencia, jitter de 5 ms, 2 % de pérdida, mapa abierto): 909 impactos vistos y 909 confirmados con 50, 100 y 150 ms. En una partida real se confirman menos, porque a veces el rival ya ha muerto por otra bala.

**Por qué 21 y no 18**: en el juego, el retraso de visión con 150 ms es de 19 a 20 ticks. Con 18 se confirmaba el 95 %. A quien juega con 100 ms o menos no le cambia nada.

**Por qué constante**: medido en la prueba de netcode ([#48](https://github.com/rubenhig/ZombieBox/issues/48)) con dos bots, jitter de 5 a 15 ms y pérdida del 2 al 5 %. La columna indica cuántos impactos vistos por el tirador confirma el servidor.

| Variante | Latencia (ida y vuelta) | Confirmados |
|----------|-------------------------|-------------|
| Límite 12, constante | 100 ms | 80-82 % |
| Límite 18, se reduce en vuelo | 100 ms | 43-48 % |
| **Límite 18, constante** | 50 ms | 98-100 % |
| **Límite 18, constante** | 100 ms | 98-100 % |
| **Límite 18, constante** | 150 ms | 98-99 % |

El retraso de visión en esa prueba era de unos 15 ticks con 100 ms y 18 con 150 ms. Con más latencia, la precisión del tirador empeora; es el límite aceptado.

**Precio a pagar**: favorece al tirador. A veces recibirás una bala que creías haber esquivado, porque el impacto se decide donde te veía quien disparó.

**Colchones a medida** ([#97](https://github.com/rubenhig/ZombieBox/issues/97)): parte de ese retraso no es de la red, sino del margen que se deja por si algo llega tarde. Era fijo; ahora cada conexión usa el mínimo que necesita en su peor momento reciente (`Cushion`). Medido con tres bots, jitter de 5 ms y 2 % de pérdida, sin correcciones y con el 100 % de los impactos confirmados:

| Latencia | Rebobinado antes | Ahora |
|---|---|---|
| 0 ms | 9,7 ticks (162 ms) | 7,1 ticks (118 ms) |
| 100 ms | 16,1 ticks (268 ms) | 13,3 ticks (222 ms) |
| 100 ms, jitter de 15 ms y 5 % de pérdida | 16,1 ticks (268 ms) | 14,1 ticks (235 ms) |

**El retraso lo declara el cliente, pero el servidor solo se cree lo que cuadra con lo que mide** ([#204](https://github.com/rubenhig/ZombieBox/issues/204)): antes bastaba recortarlo a 21, y un programa modificado elegía en cada disparo contra cuál de las últimas 21 posiciones del rival se comprobaba su bala. Ahora `ViewDelay` convierte el retraso declarado en el creíble, una vez por orden, y de ahí lo leen balas, choques, lanzamientos y el adelanto de visión:

- **Suelo y techo**: `viaje de ENet + ticks de sobra con que llegan sus órdenes`, más 1 y más 12. El viaje es el más corto (suelo) y el más largo (techo) de los últimos 8 s, porque al arrancar ENet mide de más y tarda unos 6 s en bajar. La sobra es la peor de las últimas 60 órdenes, contada desde la última vez que la orden cambió: mandarla pronto y corregirla al final no sirve.
- **Sin cambiar de golpe**: 1 tick cada 15, con 2 guardados. Un salto mayor vale cuando lo declarado lleva 20 ticks quieto: casi lo que se rebobina, así que no se puede elegir sabiendo ya dónde estaba el rival.

Las cifras salen de medir clientes limpios (`tools/netcode-bench.sh`, 0, 50, 100 y 150 ms, con jitter de 5 ms y 2 % de pérdida y con 15 ms y 5 %; 24 clientes, 2-01-2027): pasados los 8 primeros segundos declaran entre 3 y 12 ticks sobre ese suelo, siempre a 4 o más del techo, y cambian 1 tick cada 230 de media, como mucho 2 a la vez. En esas partidas el servidor no cambió el retraso de ningún disparo, y confirmó 800 de 800 impactos vistos y 701 de 702 (antes, 829 de 831 y 794 de 794).

Con clientes que mienten (`tools/delay-cheat.sh`: ametralladora, con 0, 50 y 100 ms, tres pasadas de un minuto):

| Cliente | Antes | Ahora |
|---|---|---|
| Declara siempre el máximo | Se rebobina 21 ticks (uno limpio: 8, 10 y 14) | 15, 18 y 20 |
| Uno al azar en cada disparo | De un disparo al siguiente cambia 7,4 ticks de media | 1,3 |
| El que hace que su bala dé seguro | Le valen 187 mentiras de 187 | 155 de 178 (se supone que las de 1 o 2 ticks, que aún caben) |

En impactos por cada 100 disparos ninguno saca ventaja medible sobre el limpio, ni antes ni ahora (baila ±5 entre partidas): mentir sin más descoloca la propia pantalla, y quien declara el máximo acertaba de 8 a 13 menos y ahora de 4 a 12. Lo que queda: quien además apunte con un programa puede sostener 6 o 7 ticks más que uno limpio, y moverse 2 ticks de golpe. Bajar el techo de 12 a 10 lo dejaría en 4 o 5; no se ha hecho porque un cliente real a 60 Hz lleva cerca de 1 tick más que los de la prueba, y eso está sin medir.

Para que quepa un techo, el cliente recorta ahora seguido lo que le sobra tras un tirón (1 tick cada 31, antes cada 210): al arrancar con tirón había clientes que jugaban 40 s con 10 ticks de más.

**Las balas que vienen hacia ti se dibujan en tu instante** ([#134](https://github.com/rubenhig/ZombieBox/issues/134)): tu personaje va adelantado por la predicción y el disparo ajeno llega con retraso. Dibujado tal como llega, cruza por donde para el servidor aún no estabas. Ahora la bala sale a cuatro veces su velocidad hasta alcanzar tu tick más el rebobinado de quien dispara. Tu juego hace la misma cuenta que el servidor para saber si te da; el daño lo sigue diciendo él. Por cada 100 impactos recibidos, medido con `tools/netcode-bench.sh` (50 s, mapa abierto):

| Quién dispara | Te cruzan sin dar: antes | Ahora | Te dan sin tocarte: antes | Ahora |
|---|---|---|---|---|
| Bots del servidor, 36 ms | 28 | 1-5 | 83 | 2 |
| Jugadores, 35 ms | 39 | 10 | 87 | 0 |
| Jugadores, 70 ms | 28 | 24 | 87 | 0 |
| Jugadores, 100 ms | 32 | 19 | 85 | 0 |

Lo que queda es a corta distancia: la bala llega antes de poder alcanzar tu instante. Dibujarla de golpe en su sitio no lo mejora.

**Descartado**: leer la red justo antes de simular cada tick. Ahorraría algo más, pero crea personajes en mitad de la física y Godot da errores.

**Sin resolver**: anular los impactos a quien ya está a cubierto de la bala. En 359 impactos entre bots no hubo ninguno, así que no hay datos para decidirlo; se mira en los playtests (`covered` en las medidas).

---

### Choques entre jugadores

**Decisión** ([#32](https://github.com/rubenhig/ZombieBox/issues/32)): cada jugador choca con la posición del rival **que estaba viendo**, igual que las balas. El servidor la busca en su historial con el mismo límite.

**Por qué**: chocar con la posición actual daba un resultado distinto en cada lado. Con dos jugadores empujándose 30 s, entre el 69 % y el 99 % de los snapshots llevaban una corrección de unos 8 px, incluso sin latencia. Ahora es menos del 1 %, de medio píxel.

**Coste**: a ojos de un tercero, dos jugadores que se empujan pueden solaparse un poco.

### Lo que aparece o desaparece en el mapa

**Decisión** ([#84](https://github.com/rubenhig/ZombieBox/issues/84)): todo lo que cambia por dónde se pasa o lo que se ve se anuncia antes, para un tick que todos conocen. Un aparato actúa 0,5 s después de soltarlo, y un bidón roto aguanta en pie 0,25 s.

**Por qué**: el aviso llega antes de que cuente, así que el cliente predice el choque en el mismo tick que el servidor.

### Pasos

**Decisión** ([#195](https://github.com/rubenhig/ZombieBox/issues/195)): todo el que se mueve se oye, también apuntando. Solo hay silencio quieto. Lo decide el servidor por la velocidad. Antes se podía caminar sin ruido con Shift ([#89](https://github.com/rubenhig/ZombieBox/issues/89)); apuntar ocupa su sitio, y las dos cosas a la vez harían que ir despacio lo diera todo.

## D2. Se ve todo alrededor salvo tras las paredes, y lo impone el servidor

**Decisión** ([#47](https://github.com/rubenhig/ZombieBox/issues/47)): ves lo que no tape una pared. Lo tapado se oscurece: el terreno se reconoce y los rivales no aparecen.

**Decisión** (enero de 2027): se ve en los 360 grados. Hasta entonces se veía como con los ojos, 210 grados y nada a la espalda ([#98](https://github.com/rubenhig/ZombieBox/issues/98)). Tras jugarlo se prefiere ver todo: con la cámara desde arriba esperas ver lo que rodea a tu personaje, y para esconderse ya están las paredes y el humo. El ángulo sigue en el panel F2 para poder comparar.

| Pregunta | Respuesta |
|----------|-----------|
| ¿Qué se pierde? | Acercarse por detrás en campo abierto. Para sorprender quedan las paredes, el humo y quedarse quieto |
| ¿Para qué sirve entonces hacia dónde miras? | Para apuntar: quien te ve venir aún tiene que girarse |
| ¿Cómo sabes de dónde te disparan? | Un arco rojo alrededor del personaje indica de dónde viene cada disparo recibido |
| ¿Visión de equipo? | Compartida: el servidor envía a cada uno lo que ven él o sus compañeros vivos, y nada más |
| ¿Y en Zombies? | Misma regla, con visión compartida entre compañeros |
| ¿Las balas se ven en la sombra? | No. Aparecen al entrar en tu zona visible |
| ¿Qué se oye? | Disparos siempre, con posición aproximada, salvo los de la silenciada. Pasos solo de cerca |

**Trampas**: el servidor **no envía** la posición de rivales que no ves. Si solo los tapara el cliente, un programa externo podría mostrarlos.

**Lo que se gana en red**: con 210 grados, al girarte de golpe quien estaba detrás tardaba en aparecer unos 200 ms. Con 360 ya no ocurre.

**Sin apariciones bruscas**: el servidor da por visible a un rival un poco antes de que asome, con un margen de unos 150 ms de movimiento. El cliente decide el momento exacto de dibujarlo. Al reaparecer se vacía su historial de interpolación, para que no se deslice desde el último sitio donde se le vio.

**Cómo está hecho**: `VisibilityMap` calcula las líneas de visión con las paredes del mapa. La usan el servidor para filtrar y el cliente para dibujar la sombra. `Gaze` calcula cuánto se distingue algo según la distancia y, si el ángulo es menor de 360, hacia dónde se mira; la usan también los bots. Una bala ajena se envía cuando entra en tu vista, no cuando se dispara, porque su origen delataría al tirador. Lo que se oye sin verse llega situado en el centro de una casilla (256 px los disparos, 96 px los pasos, que solo se oyen a menos de 450 px), sin decir de quién es, y suena apagado.

### Lo que se sabe de una silenciada

**Decisión** ([#176](https://github.com/rubenhig/ZombieBox/issues/176)): a un rival que no ve a quien dispara no se le envía nada del disparo. Ni el sitio aproximado ni que lo ha habido, esté a la distancia que esté.

| Quién | Qué recibe |
|---|---|
| Rival que no ve a quien dispara | Nada |
| El mismo, si la bala entra en su vista | La bala y su dirección: ni quién es, ni cuánto llevaba volando ni cuánto le queda ([D7](#lo-que-delata-un-disparo)) |
| A quien le da | El daño y el arco rojo con la dirección. Saber de qué lado viene es lo mínimo para poder responder |
| Rival que ve a quien dispara | Todo, también el sonido. En el instante en que el servidor ya lo cuenta y aún no ha asomado, no suena |
| Compañeros | Todo, como siempre |
| Cegado, sea rival o compañero | Como quien no ve, salvo que lo tenga al lado |

**Ver es lo mismo que para todo lo demás**: con tus ojos, los de un compañero o una cámara de tu equipo ([D7](#d7-aparatos-y-humo)).

**Qué arma lleva cada uno** tampoco se envía a los rivales, solo a él y a su equipo. Una bala sin dueño sí dice con qué arma es, porque se dibuja, y si solo un rival llevara la silenciada sería como decir su nombre. De un rival se sabe lo que se le ve en la mano y lo que salga en los avisos de bajas.

Al morir se dice quién ha sido y con qué arma, y en los modos de una vida se ve la repetición: para entonces ya no ayuda a quien ha caído.

**Comprobado**: en `tools/teams8.sh` la mitad lleva la silenciada, y cada cliente falla si le llega un ruido suyo, el nombre de un tirador que no ve o lo que le queda de vuelo (`SilenceCheck`). Quitando cada regla en el servidor, la prueba falla; también si no ha habido disparos con que comprobarla.

**Coste**: con 8 jugadores son 28 parejas, unas pocas líneas de visión por pareja y tick. Asumible.

---

## D3. Movimiento y disparos con mensajes propios

**Decisión** (base para [#10](https://github.com/rubenhig/ZombieBox/issues/10), confirmada con datos en [#48](https://github.com/rubenhig/ZombieBox/issues/48)): `MultiplayerSynchronizer` y `MultiplayerSpawner` se quedan para lo que cambia poco. Lo que ocurre cada tick usa mensajes propios.

| Dato | Mecanismo |
|------|-----------|
| Inputs | Mensaje no fiable cada tick, con los últimos inputs repetidos para tolerar pérdidas |
| Posición, velocidad y apuntado | Snapshot no fiable por jugador, filtrado por lo que puede ver |
| Disparos, daño y muertes | Mensaje fiable |
| Vida, marcador, tiempo y estado de partida | Sincronización de Godot |

**Por qué**: la sincronización automática no garantiza un input por tick, que es lo que necesita la predicción, ni permite un snapshot distinto por jugador con su último input confirmado.

**Resultado de la prueba**: predicción sin correcciones en condiciones normales (2 en todos los ensayos con la versión final) y unos 18 kbps de bajada por cliente con 2 jugadores. Falta medirlo con 8.

**Trampa a evitar**: los paquetes se guardan al llegar y se procesan dentro de `_PhysicsProcess`. Fuera de él, `MoveAndSlide` usa el tiempo de render y la resimulación avanza de menos. En la prueba causó correcciones en el 25-49 % de los snapshots.

---

## D4. Reglas de modo separadas de la sesión

**Decisión** ([#11](https://github.com/rubenhig/ZombieBox/issues/11)):

- **SessionSystem** gestiona conexiones, carga del mapa y ciclo sala → partida → resultados → revancha. No sabe a qué se juega.
- **GameMode** (clase base) define las reglas: inicio, respawn, puntuación, quién puede dañar a quién y cuándo termina. `DeathmatchMode` y `ZombiesMode` la implementan.
- El servidor elige modo con `--mode`; por defecto, Deathmatch. Las oleadas son cosa de `ZombiesMode`.

**Armas**: cada arma es un recurso `WeaponData` con sus valores. Un único componente `WeaponHolder` dispara cualquiera. Solo se escribe código para un arma cuando se comporta de forma realmente distinta. Sustituye a la idea de una clase `IWeapon` por arma.

**Daño**: se aplica siempre a través de `DamageInfo` (cantidad, atacante, arma, posición). El modo decide si es válido según los equipos. Las bajas se cuentan al morir la víctima, no al impactar.

**Equipos**: `Player.Team` vale 1 o 2, o 0 en los modos en que cada uno va por su cuenta. Lo reparte el servidor al empezar.

---

## D5. Valores de partida y dónde viven

**Decisión** ([#8](https://github.com/rubenhig/ZombieBox/issues/8)): los valores viven en recursos `.tres` editables, no en el código. Manda el servidor.

La vida pasa a una escala de **100**. Con 3 puntos no se puede diferenciar armas: la metralleta sería siempre mejor o siempre peor. En Zombies, "un corazón" equivale a 34.

| Jugador | Valor |
|---|---|
| Vida | 100, sin regeneración |
| Velocidad | 240 px/s |
| Colisión | Círculo de 20 px de radio (la cápsula actual es mucho mayor que el dibujo) |

| Arma | Daño | Cadencia | Bala | Dispersión quieto / corriendo | Cargador | Recarga | Mata en |
|------|------|----------|------|------------|----------|---------|---------|
| Pistola | 26 | 4 por segundo | 900 px/s | 0 / 3 grados | 8 | 1,1 s | 4 impactos, 0,75 s |
| Metralleta | 17 | 9 por segundo, automática | 800 px/s | 2 / 4 grados | 24 | 1,9 s | 6 impactos, 0,6 s |
| Escopeta | 15 × 8 | 1,5 por segundo | 850 px/s, llega a 357 px | 9 / 12 grados | 5 | 2,2 s | 1 disparo hasta unos 145 px, 2 a media distancia |
| Rifle | 70 | 0,9 por segundo | 1700 px/s | 0 / 14 grados | 4 | 2,3 s | 2 impactos, 1,1 s |
| Silenciada | 14 | 7,5 por segundo, automática | 1100 px/s | 0,5 / 2,5 grados | 20 | 1,7 s | 8 impactos, 0,9 s |
| Ametralladora pesada | 20 | 8 por segundo, automática | 900 px/s | 3 / 10 grados | 60 | 4 s | 5 impactos, 0,5 s |

La munición total es infinita, pero hay cargador y recarga, y moverse abre la dispersión.

**Por qué**: en la primera prueba (29-12-2026) lo mejor era no soltar el gatillo. Ahora disparar y correr tienen un coste. Son valores de partida: se ajustan jugando con el panel (`F2`) y el resumen de cada partida.

**La dispersión cuenta los últimos 200 ms** ([#138](https://github.com/rubenhig/ZombieBox/issues/138)): es la media de lo que pedía moverse en los últimos 12 ticks. Pararse tarda 200 ms en dar toda la precisión y arrancar tarda lo mismo en quitarla; la mirilla enseña ese valor. Antes solo contaba el tick del disparo, y una macro que soltara la tecla un instante disparaba corriendo sin fallar.

Sale de los comandos, no de la posición ni de la velocidad, así que servidor y cliente obtienen lo mismo sin enviarse nada, y no le afectan los choques, las correcciones ni reaparecer. Solo difieren si el servidor repite un movimiento perdido justo al arrancar o al pararse; como no se guarda nada más que esos 12 ticks, se iguala solo.

### Una principal y la pistola

**Decisión** ([#176](https://github.com/rubenhig/ZombieBox/issues/176)): en el multijugador cada uno elige **un arma principal** y todos llevan la pistola. El servidor rechaza cualquier otra combinación. A quien tenía guardadas dos armas le queda la primera que fuera principal. Zombies no cambia: se empieza con la pistola y se compran hasta dos.

**Cambiar de arma o de aparatos espera a la siguiente vida.** La excepción es quien acaba de entrar, que aparece antes de que llegue lo que ha elegido: se le da una sola vez, si llega en sus primeros 2 s de juego y no ha disparado ni lanzado nada (`Player.CanStillEquip`). Los aparatos conservan su espera aunque cambien por ese camino.

**Por qué**: con dos principales se cubren todas las distancias y no hacen falta ni los aparatos ni los compañeros. Con una, cada uno tiene un punto débil que tapar. Además, la pistola ganaba a la metralleta a cualquier distancia.

Cada principal gana en una distancia y flojea en otra. Segundos hasta eliminar a alguien que se mueve de lado, quieto / andando quien dispara, en la distancia de cada una:

| Principal | Su distancia | Ella | La pistola | Punto débil |
|---|---|---|---|---|
| Escopeta | 100 px | 0,12 / 0,12 | 1,09 / 1,07 | A 300 px tarda más de 5 s |
| Metralleta, andando | 200 px | 1,04 / 1,12 | 1,23 / 1,27 | A 600 px, más de 4 s |
| Ametralladora pesada, quieta | 320 px | 1,11 / 2,90 (a 300) | 1,46 / 1,62 | Frena y tarda 4 s en recargar |
| Silenciada, andando | 450 px | 1,97 / 2,30 | 2,10 / 2,96 | Necesita 8 impactos |
| Rifle, quieto | 650 px | 2,23 / 12,77 (a 600) | 3,14 / 5,51 | Andando no acierta |

**Qué cambió y por qué**
- **Pistola**, de 34 a 26 de daño: cuatro impactos en vez de tres. Sigue matando de uno al zombi de 26 de vida, así que las primeras oleadas son igual de duras.
- **Metralleta**, de 13 a 17 de daño y de +9 a +2 grados al moverse: es la que se usa sin parar, y corriendo no acertaba ni de cerca.
- **Escopeta**, de 13 a 15 por perdigón y de 1,1 a 1,5 disparos por segundo: su único disparo bueno fallaba con un perdigón desviado. No mata de uno a 170 px, lo que quedará a la vista con la futura cegadora.
- **Rifle**, igual.

**La pesada frena al disparar**: al 35 % de la velocidad, desde cada disparo hasta medio segundo después. Es un dato del arma (`FiringSpeedShare`, `SlowSeconds`) y vale para cualquiera. Lo calculan servidor y cliente con los ticks de los disparos, dentro del mismo movimiento que se repite al corregir. El snapshot propio lleva además el último disparo que frena según el servidor (2 bytes): si se pierde uno, se corrige una vez. Sin eso había una corrección por snapshot hasta el siguiente disparo, ocho en la prueba.

**Duelos entre bots** (`tools/weapons-measure.sh 20`): % que gana cada una contra todas las demás. Margen de ±5 a ±6; en cada pareja, de ±10 a ±11.

| | Desde dos puntos del mapa | Cara a cara, a 150-250 px |
|---|---|---|
| Rifle | 65 | 48 |
| Silenciada | 57 | 59 |
| Ametralladora pesada | 52 | 50 |
| Metralleta | 47 | 53 |
| Escopeta | 30 | 40 |

Ninguna gana a todas. La escopeta pierde porque casi todos empiezan más lejos de sus 145 px y los bots van de frente: no rodean ni usan humo para acercarse. Los bots no son personas: sirve para comparar un cambio con lo de antes.

### Apuntar

**Decisión** ([#195](https://github.com/rubenhig/ZombieBox/issues/195)): mantener clic derecho o Shift deja la velocidad en el 55 % y la dispersión en la mitad, con una entrada de 0,15 s. Los números están en `GameSettings` y se mueven en el panel F2.

**Nunca hay precisión sin lentitud.** El comando lleva un bit en cada tick, y servidor y cliente cuentan lo mismo (`Steadiness`): la lentitud son los ticks apuntados de los últimos 9, y la precisión, solo los seguidos hasta ahora. Alternar muy deprisa frena y no da nada. El estado propio lleva los últimos 15 ticks (2 bytes), para que un comando perdido se corrija una vez; los demás reciben solo si alguien apunta, para la postura.

**Cada arma** dice cuánto lo aprovecha (`AimGain`) y cuánto se adelanta la vista (`AimReach`): rifle 320 px, silenciada 250, metralleta y pesada 220, pistola 180 y escopeta 120. La escopeta no gana precisión, porque no debe matar de uno a 170 px. La pesada gana la mitad: al disparar ya va frenada y apuntar le cuesta menos.

Segundos hasta eliminar a quien se mueve de lado, andando / andando y apuntando, y % de duelos que gana quien apunta contra quien no, los dos andando y con puntería perfecta (`tools/weapons-measure.sh`):

| | 100 px | 300 px | 600 px |
|---|---|---|---|
| Pistola | 1,08 / 1,09 · 15 % | 1,73 / 1,49 · 26 % | 5,54 / 3,61 · 57 % |
| Metralleta | 0,88 / 0,88 · 9 % | 1,59 / 1,28 · 30 % | 6,26 / 3,95 · 63 % |
| Silenciada | 1,25 / 1,25 · 5 % | 1,62 / 1,56 · 27 % | 3,65 / 2,65 · 60 % |
| Escopeta | 0,12 / 0,12 · 47 % | 6,65 / 6,31 · 19 % | No llega |
| Rifle | 3,93 / 1,89 · 52 % | 8,97 / 5,48 · 66 % | 12,70 / 10,27 · 66 % |
| Ametralladora pesada | 1,05 / 0,86 · 11 % | 2,87 / 2,15 · 57 % | 8,12 / 6,33 · 49 % |

Quien apunta es un blanco más fácil, y por eso de cerca pierde. Rifle y pesada son las que fallan andando: para ellas apuntar es el punto medio, y quedarse quieto sigue siendo mejor.

**El ratón sobre alguien.** El ratón señala el suelo que hay debajo a la altura de las armas. Con la cámara inclinada, apuntando a la cabeza ese punto queda detrás de él, y disparando de lado la bala pasaba de largo: con el rifle acertaban 8 de 16 direcciones a la cabeza y de 10 a 12 a los pies. Ahora, sobre la silueta de alguien a la vista, se apunta a donde el rayo del ratón pasa más cerca de su eje (`Silhouette`). No es una ayuda: fuera de la silueta no cambia nada, el desvío a un lado se queda como está, no sigue a nadie y quien no se ve, o se ve a medias en el humo, no cuenta. Lo mide `tools/aim3d.sh`.

**La cámara** se adelanta más o menos según lo lejos que esté el cursor en la pantalla, no en el mapa, así que no se persigue a sí misma. Va por la línea del tiro: al empezar a apuntar, el disparo no se desvía. No pasa del borde del mapa; ahí solo se mueve en el eje que queda libre y hay que corregir un poco.

**El servidor no limita lo que se envía fuera de la pantalla.** Envía a quien se ve sin paredes por medio, también más allá de lo que cabe. De las parejas de sitios que se ven, caen fuera de la pantalla entre el 0 % (Patio, Pasillos y Cruce) y el 17 % (Warehouse). Con un margen de 280 px, que es lo que hará falta para apuntar y para mover la cámara a mano, quedaría entre el 1 y el 5 %: es todo lo que se ganaría a cualquier tramposo. A cambio habría que tocar las balas, el sitio de los disparos, la silenciada y lo que ven las cámaras del equipo. Si se hace, en una sola función del servidor que diga hasta dónde ve cada uno, junto a `Sight`, y solo para las posiciones de rivales.

### Cámara, zoom y rueda

**Decisión** ([#198](https://github.com/rubenhig/ZombieBox/issues/198)): hay tres cámaras, a elegir en Ajustes, y se juega con la fija hasta que se decida cuál queda. Las cuentas están en `CameraRules` y todo pasa por `PlayerCamera`.

| Cámara | Qué hace |
|---|---|
| Fija | Siempre encima del personaje |
| Sigue al ratón | Con el cursor a menos de 200 px del personaje no se mueve. Más lejos se adelanta hacia él, y en el borde de la pantalla, del todo |
| Manual | El ratón en el borde la empuja, y se queda donde se deje. C la centra; al reaparecer vuelve sola |

**Mismo alcance**: 432 px a los lados y 243 arriba y abajo para las dos que se mueven. Con más, el personaje queda bajo lo escrito en pantalla.

**La manual se queda a esa distancia del personaje, no en un sitio del mapa.** Es la «semibloqueada» de League of Legends y no la libre: allí se camina con clics y la cámara puede irse a otra parte. Aquí se corre con WASD y el personaje tiene que verse siempre: quieta en el mapa, llegaría a su tope con el personaje corriendo hacia el lado por el que menos se ve, y habría que empujarla sin parar con el mismo ratón con el que se apunta.

**No se persigue a sí misma.** Lo que se adelanta sale del sitio del cursor en la pantalla, medido desde donde estaría el personaje sin adelantarla. Corriendo con el ratón quieto, el personaje no se mueve ni un píxel de su sitio.

**Apuntar completa lo que falte** hasta el alcance del arma, no se suma. Con cualquier cámara se ve igual de lejos, y la que ya iba adelantada da un salto menor al empezar: con el rifle y el cursor a media distancia, 156 px en lugar de 234. Solo la manual, ya en su tope, no añade nada: habría que torcer el tiro.

**Qué se ve de más.** % de parejas de sitios sin paredes por medio que caben en la pantalla:

| | Fija | Sigue o manual | Fija, apuntando con rifle | Las otras, apuntando con rifle |
|---|---|---|---|---|
| Calle Mayor | 88,3 | 93,7 | 94,9 | 94,9 |
| Estación | 93,5 | 97,5 | 97,9 | 97,9 |
| Mercado | 85,5 | 92,3 | 92,9 | 93,2 |
| Oficinas | 88,4 | 93,8 | 93,5 | 93,9 |
| Warehouse | 82,9 | 91,1 | 92,1 | 92,4 |
| Cruce, Pasillos y Patio | 100 | 100 | 100 | 100 |

Sin apuntar, las dos que se mueven enseñan entre 4 y 8 puntos más que la fija. La tiene quien la elija, pero si al final queda una sola será lo más justo. Entre ellas el alcance es el mismo; la diferencia es que con la manual se puede mirar a un lado y apuntar a otro. Si el servidor limitara lo que envía al alcance de la manual, quitaría entre el 0 y el 9 % de esas parejas.

**El ratón no sale de la ventana** con la manual, solo mientras se juega: en la pausa, los menús y al cambiar de programa queda suelto. En un Mac usa la pantalla completa que esconde el Dock y la barra de menús, para que el borde sea de la cámara.

**El zoom solo acerca**, hasta 1,6: la vista normal es la más lejana. No cambia a quién se dibuja (`View3D.Frame`) ni la repetición. Va con Ctrl y la rueda, con Cmd en un Mac (allí Ctrl y la rueda puede ser la lupa del sistema) o pellizcando.

**Un gesto de la rueda, un cambio de arma** ([#199](https://github.com/rubenhig/ZombieBox/issues/199)). Un Mac manda decenas de avisos por gesto, también por inercia. Cuenta el primero, y los demás no hasta 0,2 s de silencio o hasta que se da la vuelta (`WheelGesture`). Godot 4.5.1 entrega dos veces cada gesto de los dedos: se descarta el repetido.

| Deathmatch | Valor |
|---|---|
| Final | 5 minutos o 15 bajas |
| Reaparición | 3 s, en el punto más alejado de los rivales |
| Invulnerabilidad | 2 s, o hasta disparar |

Los números de Zombies se fijan en [#7](https://github.com/rubenhig/ZombieBox/issues/7), cuando le toque.

---

## D6. Las teclas son de cada uno

**Decisión** ([#146](https://github.com/rubenhig/ZombieBox/issues/146)): se juega con WASD, y cada uno puede mover todas las teclas en bloque, usar la disposición de zurdos o cambiarlas una a una.

- **Teclas físicas**: cuenta el sitio, no la letra. Lo que se enseña es lo que pone en el teclado de cada uno, así que en uno español sale la Ñ.
- **Bloque**: las de las filas de números y letras. Cada una se mueve las mismas columnas en su fila y ninguna se sale. Arriba y abajo no: las filas no están alineadas y se perdería la forma de la mano. La de marcar no pone límite: si no cabe, va a la tecla libre más cercana de su fila y las demás no se mueven.
- **Zurdos**: en espejo, no desplazadas. Al desplazarlas, recargar y apuntar le tocan al meñique.
- **Apuntar y el marcador** están en la orilla. Con la mano a la derecha pasan de Shift a la tecla siguiente a la L, y de Tab a Borrar. Shift derecho no sirve: mantenerlo ocho segundos abre un aviso de Windows.
- **Apuntar** tiene además el botón del ratón que no dispara; con los botones cambiados, el otro. Se puede mantener o alternar. Lo que alguien tuviera puesto para caminar pasa a ser de apuntar.
- **Esc y las F** no se mueven ni se pueden cambiar. Espacio queda libre: solo se dispara con el ratón.
- **Aparatos en Q y F** ([#141](https://github.com/rubenhig/ZombieBox/issues/141)), al lado de la mano que mueve, y las armas en 1, 2 y la rueda. A quien ya jugaba se le avisa una vez.
- **Centrar la cámara** va en la C, y en la M para zurdos. Se mueve con el bloque sin ponerle límite, como la de marcar. No es Espacio, que queda para otra cosa.
- **Nunca dos acciones en una tecla**: si ya era de otra, se intercambian y se dice.

Se guarda solo lo que se aparta de la disposición elegida: si cambian las teclas normales, a quien no las ha tocado le llegan las nuevas.

---

## D7. Aparatos y humo

**Decisión** ([#142](https://github.com/rubenhig/ZombieBox/issues/142)): fuera barricada, señuelo y alarma. Su sitio lo ocupan los **aparatos**, que se lanzan. El primero es el humo. El bidón deja de llevarse y pasa a estar fijo en algunos mapas.

**Gesto** ([#192](https://github.com/rubenhig/ZombieBox/issues/192)): un toque lanza al cursor. Mantener la tecla enseña el alcance y dónde cae; soltarla, o el clic de disparar, lo lanza; el otro clic cancela, y no empieza a apuntar el arma hasta soltarlo y volver a pulsarlo. Antes un toque corto no lanzaba y explicaba cómo se usa: en una pelea hacía perder el lanzamiento.

**Se lanza por encima de las paredes.** El comando lleva el hueco y la distancia; dónde cae lo calcula el servidor con `GadgetRules.Landing`, hasta 450 px. La guía, los bots y el cliente usan la misma cuenta.

| Pregunta | Respuesta |
|---|---|
| ¿Y si se señala una pared? | Cae en el hueco libre más cercano de esa misma línea, a un lado o al otro. La guía marca con una cruz lo señalado |
| ¿Puede caer donde nadie llega? | No: ni fuera del mapa, ni en un hueco cerrado, ni tras una puerta de Zombies sin abrir. Tiene que poderse ir andando desde quien lanza |
| ¿Tarda más si va lejos? | No: todos los vuelos duran medio segundo |

**Se eligen dos distintos de los tres** en Personalizar. El servidor no acepta otra cosa (`GadgetSlots.IsValid`).

**Cada modo dice qué aparatos tiene, cuántos usos y cuándo vuelven** (`GameMode.Gadgets`, `GadgetUses` y `RechargeSeconds`). Lo que dura el efecto de cada aparato y lo que tarda en volver es un dato suyo (`GadgetTiming`).

**La espera es del hueco y la lleva el servidor** (`GadgetSlots`): viaja el tick en que vuelve, así que el cliente cuenta solo. Morir no la toca. Al cambiar de aparato esperan los dos, el hueco y el que se deja: si se vuelve a coger sigue donde estaba, y si cambia de hueco se lleva su espera. Quien se va y vuelve con la misma cuenta la recupera; quien entra sin cuenta a una partida empezada espera como si los hubiera gastado, porque no se sabe si es el mismo. Si vuelve sin haber cerrado la conexión anterior (se ha cortado la red, o entra dos veces), la vieja se echa y se limpia igual que si se hubiera ido (`NetworkSystem.Kick`), y la partida no se da por vacía mientras entra. Entra con una vida nueva, y en ella lleva lo que haya elegido. Lo que le queda a alguien y cuándo vuelve se envía solo a él y a su equipo.

**Humo en los puntos de aparición**: nadie aparece dentro de uno si hay otro sitio. No hace falta más: el humo tapa igual a quien espera fuera, y la protección de 2 s sigue. Prohibir lanzarlo ahí diría dónde se aparece.

### La regla del humo

**Si la línea entre dos personas toca humo, solo se ven a menos de 80 px, y las dos por igual.** Manda sobre la cercanía y sobre la visión compartida, que se cuenta con los ojos de cada uno. Corta la vista, no las balas. Una nube mide 130 px de radio: crece en 0,3 s, dura 8 y se deshace en 0,75. Lo que se dibuja mide siempre lo mismo que lo que tapa.

`Sight` responde a «qué puede saber A de lo que hay en B», con paredes, mirada, alcance y humo. Es la única cuenta: la usan el envío de posiciones, los ruidos, las balas, los bots, el dibujo y la comprobación de los clientes. Lo que se añada a la vista se añade ahí.

| Pregunta | Respuesta |
|---|---|
| ¿Y el margen de 65 px por el que se avisa antes de que alguien asome? | Solo para las paredes. Con humo, quien está dentro asomaría siempre |
| Entonces, ¿quien sale del humo aparece tarde? | No: se ve todo en el mismo tick, también el humo. Solo se adelanta a quien mira, lo que él ya lleva andado en su pantalla: como mucho 48 px, con el retraso que mide el servidor y solo si de verdad ha avanzado |
| ¿Y si chocan dentro? | A 80 px ya se conocen, así que el choque se predice como siempre |
| ¿Y si doy a alguien que no veo? | Sabes que has dado, no dónde. El aviso llega cuando la bala ya habría acabado su recorrido: lo que tarda en dar diría a qué distancia está |
| ¿Delatan los disparos? | Sí, desde dónde. La bala se ve al salir del humo, y con ella la línea en la que está quien dispara. Aceptado. Qué se puede sacar y qué no, [más abajo](#lo-que-delata-un-disparo) |
| ¿Se sabe quién lanza? | No. Quien no lo ve recibe solo la caída, los últimos 0,2 s, siempre desde la misma distancia, y la nube cuando alguna parte de su borde se ve. Con la caída le llega también dónde acaba, aunque una pared tape ese sitio: se calcula igual con lo que ve, porque todos los vuelos duran lo mismo. En pantalla solo se dibuja lo que alcanza la vista |
| ¿Y la vida de un rival? | Solo la recibe quien lo ve. Los demás saben si está vivo |

### La regla de la cegadora

**Ciega a quien la haya tenido en la mitad de delante en algún momento de los últimos 200 ms, a 350 px o menos y sin nada en medio al estallar** ([#143](https://github.com/rubenhig/ZombieBox/issues/143)). Un cegado solo ve hasta 170 px durante 1,2 s: ni lo que ven sus compañeros, ni a ellos, ni desde dónde lanzan o disparan. No ciega a los compañeros de quien la lanza, aunque se haya ido de la partida cuando estalle. Lo decide el servidor, y lo que no debe ver no se le envía.

| Pregunta | Respuesta |
|---|---|
| ¿Por qué 200 ms y no el instante? | Un programa se giraría justo entonces y sería inmune |
| ¿Y quien tiene mala conexión? | Cae y estalla en un tick anunciado, que cada uno ve en el de su propio personaje: girarse a tiempo en pantalla es girarse a tiempo |
| ¿Hay margen en los 170 px? | Ninguno, ni lo que lleva andado en su pantalla. Solo cuenta dónde lo tiene el servidor |
| ¿Espera la pantalla al servidor? | No: el cliente hace la misma cuenta con su personaje y se oscurece ya. Si el servidor dice que no, se aclara |
| ¿Y si cae en el humo? | Se sabe al caer, medio segundo antes, y se anuncia a quien conoce esa nube: se deshace para todos en el mismo tick |
| ¿Se sabe quién está cegado? | Sí, si lo ves: lleva un ojo tachado encima |

**Por qué has muerto**: el servidor añade la causa cuando no era evidente (estabas cegado, te vio su cámara, a través del humo, fuera de la caja), nunca el sitio, y solo se la dice a la víctima. Cuenta el humo que había en la pantalla de quien disparó al dar la bala, entre el sitio desde el que disparó y donde veía a la víctima.

### Saber que has dado

**Cada cosa tiene su forma y su sonido** ([#193](https://github.com/rubenhig/ZombieBox/issues/193)): bala, baja, explosión y cegadora (`HitKind`, `HitMarks`). Las formas se distinguen sin el color.

- **La cegadora y la explosión las confirma el servidor** (`NetcodeSystem.Hits.cs`): dos bytes, con qué y a cuántos. Nunca a quién ni dónde, porque puede que no los veas.
- **A cuántos ha cegado sí se dice**, aunque estén tras una pared. Revela que había alguien a menos de 350 px de donde cayó. Aceptado: es lo que se gana por gastarla bien.
- No cuentan los compañeros ni uno mismo.

### Lo que delata un disparo

Vale para quien dispara a escondidas, tras humo o tras una pared, si su bala llega a verse. Si no se ve, solo llega el ruido, situado en una casilla de 256 px.

| Quién mira | Qué puede sacar |
|---|---|
| Cualquiera, jugando | La línea de cada bala. Dos balas distintas desde el mismo sitio, o dos perdigones de un solo escopetazo, se cruzan donde está quien dispara |
| Un programa modificado, salvo con la silenciada | **El punto exacto desde el que se disparó, con una sola bala**: por lo que le queda de vuelo, o por el tiempo entre oír el disparo y verla |
| Nadie | Dónde está después si se mueve, ni nada de quien no dispara |

- **Por qué se acepta**: quien juega limpio ya puede cruzar las líneas. Esconder lo que le queda a la bala no lo evitaba y la dibujaba hasta 200 px más lejos que de verdad, atravesando o parándose en gente a la que no daba.
- **La silenciada no lo acepta** ([#176](https://github.com/rubenhig/ZombieBox/issues/176)): a quien no ve a quien dispara no le llega ningún ruido, así que lo que le queda a la bala sería lo único que dijera de cuán lejos viene. Se envía siempre su vuelo entero, igual a 20 px que a 1600. A cambio, en esa pantalla puede seguir hasta 1650 px más allá de donde se ve aparecer, aunque de verdad ya haya acabado, y cruzar a alguien sin dar. Queda lo mismo que a quien juega limpio: cruzar las líneas de dos balas. Lo comprueban `NewWeaponsTest` y, en cada partida de prueba, `SilenceCheck`.
- **Quién dispara no se envía.** Va redondeado a 3 ticks (50 ms) el retraso con el que veía, que hace falta para dibujar la bala en tu instante. Con conexiones muy distintas, un programa modificado aún podría suponer quién es.
- **Si la bala da a alguien a quien no ves, en tu pantalla sigue**: pararla diría dónde está esa persona.

**Comprobado**: `tools/rounds8.sh` y `tools/teams8.sh` lanzan humos sin parar y fallan si alguien recibe a un rival que no debería. Quitando la regla solo al enviar, fallan los 8 clientes. Cada cliente comprueba también que lo que ve volar de un rival lo tenía a la vista uno de los suyos en ese mismo tick.

### La cámara

Un punto de vigilancia ([#144](https://github.com/rubenhig/ZombieBox/issues/144)): ve 320 px a la redonda durante 40 s, sin atravesar paredes ni humo. Una por jugador: la nueva apaga la anterior. En Último en pie es lo único que se puede usar en la preparación, y se apaga al caer su dueño y al acabar la ronda. Una cegadora la apaga 5 s, salvo que haya una pared o humo en medio (`CameraField.Blind`), y no dice a quién se la ha apagado.

- **Son otros ojos del equipo.** Entra en la misma cuenta de `Sight`, sin adelantarse por el que mira, porque no se mueve. Sus ojos van en cada snapshot, así que el cliente puede comprobar que no recibe de más.
- **Un rival solo sabe de la que ve.** Nunca de quién es ni cuándo se acaba, y su número es al azar: seguidos dirían cuántas se han puesto. En el aire solo la recibe quien la ve salir de la mano: con un trozo del vuelo se calcularía dónde está escondido quien la lanza. Ese ya recibe dónde caerá, aunque no llegue a ver el sitio. Aceptado: con la dirección y el alcance se adivina igual, y por eso conviene no lanzarla delante de nadie.
- **Pita a los rivales a menos de 220 px**, en un sitio aproximado si no la ven. Se rompe de un disparo, que la atraviesa: así la bala va igual en todas las pantallas.
- **«Te vio su cámara»** sale si en los últimos 2,5 s la cámara enseñó a la víctima a quien la mató sin que él la viera.
- **Aviso**: `CameraSystem.Sightings` da a quién ven mis cámaras y si ya está en pantalla. De ahí salen el sonido, la flecha del borde y, en 3D, la ventana pequeña.

---

## D8. Marcas para el equipo

**Decisión** ([#158](https://github.com/rubenhig/ZombieBox/issues/158)): con T se señala a los compañeros lo que hay bajo el cursor. Mantenerla 0,2 s abre una rueda con Peligro, Voy, Ayuda y Atacad. La marca dura 5 s, dice quién la ha puesto y, si no cabe en la pantalla, sale una flecha en el borde.

- **El cliente dice dónde, no qué.** Lo decide el servidor: un rival que ese jugador tuviera en pantalla, también por los ojos de un compañero o por una cámara del equipo; un compañero caído; algo del modo (bandera, zona, placa, compra); un humo o una cámara suyos; o el suelo.
- **Marcar donde se esconde alguien dice «aquí»**, igual que si no hubiera nadie. Solo cuentan los rivales ya enviados a ese jugador y que veía en ese momento, sin el margen con el que se avisa antes de que alguien asome.
- **Cegado**, solo cuentan los rivales que tenga a menos de 170 px: ni los que ven los suyos ni los de las cámaras. Lo demás sale «aquí». Sí recibe las marcas de sus compañeros, que son un aviso como la voz y dicen dónde está lo marcado, no dónde están ellos.
- **«Enemigo» no sigue a nadie**: se queda donde se le vio. Cuenta lo que había en pantalla al pulsar, no al soltar; el servidor retrocede como mucho 33 ticks (0,55 s): lo de una bala y lo que puede durar un toque. Por los ojos de un compañero, cuenta lo que él miraba entonces, que es lo que salía en la pantalla. Vale también a quien se viera 3 ticks antes (0,05 s): quien corre pegado a una esquina se esconde un instante suelto.
- **Una bandera que alguien lleva no se puede señalar**: no todos saben dónde está.
- **Tres cada cinco segundos** por jugador, dentro del mapa. Las demás se descartan sin avisar. De cada uno se ve solo la última.
- **La alarma suena como mucho cada 2 s**; las urgentes de en medio suenan como una marca cualquiera.
- **Silenciar a alguien**: en la pausa hay un botón por compañero. Deja de ver y oír sus marcas quien lo pulsa, hasta que sale de la partida, y el otro no se entera.
- **Los muertos no marcan, en ningún modo.** En Último en pie miran por los ojos de quien los mató, así que contarían lo que los suyos no saben. Hoy allí no hay equipos y la tecla no hace nada; si los hubiera, un muerto recibiría las marcas de los suyos, pero no podría poner ninguna. Un caído en Zombies sigue vivo y sí puede.
- **Los bots** a menos de 900 px van a mirar, salvo que tengan a alguien delante o lleven una bandera. Ante «Peligro» miran sin acercarse, y «Voy» no les pide nada. No giran lo que ya han decidido disparar o lanzar, y lo olvidan cuando caduca la marca o empieza otra partida.

**Comprobado**: en `tools/teams8.sh` los 8 clientes marcan sin parar, también muertos y pidiendo tipos que no pueden elegir. Falla si a alguien le llega una marca de un rival, o si a un cegado que tantea donde vio a los rivales por última vez se le confirma alguno lejano.
