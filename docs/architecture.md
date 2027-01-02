# ZombieBox - Arquitectura

Cómo está construido el juego y qué reglas sigue el código. El porqué de cada decisión está en [decisions.md](./decisions.md), que manda si hay contradicción. Lo que aún no existe está marcado con su hito.

---

## 1. Visión general

Shooter top-down online en Godot 4.5 y C#, con varios modos sobre una base común y hasta 8 jugadores. Un mismo proyecto hace de cliente y de servidor dedicado (`--server`).

```
Clientes (Godot)  <-- ENet/UDP -->  Servidor dedicado (Godot headless)
        \                                   /
         \------ HTTP ---> Backend <-------/      repositorio aparte
```

El [backend](https://github.com/rubenhig/ZombieBox-backend) (Nakama) lleva cuentas, amigos, salas y estadísticas. Quien juega solo entra desde una sala; a un servidor suelto se entra con `--connect`, para desarrollar y probar. La dirección del backend va con cada versión (`application/config/backend` en `project.godot`: la local al desarrollar y `backend.template` en las exportadas).

**De la sala a la partida** (`scripts/Online/`)

1. `Online` guarda la sesión y la sala, y sigue conectado mientras se juega.
2. `GameHost` es un servidor de partida en reserva (`--host`, `tools/host.sh`). Pregunta al backend cada segundo si hay algo que jugar y lo arranca con los mismos argumentos que se usarían a mano.
3. La sala da a cada jugador un pase firmado. `NetworkSystem` lo comprueba antes de dejarle entrar: de él salen el nombre, el equipo y lo que puede llevar puesto.
4. Al acabar, `GameHost` envía los resultados y se apaga; `tools/host.sh` arranca otro limpio.

`tools/online.sh` lo prueba entero con un backend de usar y tirar.

### Principios

1. **El servidor decide.** El cliente envía intenciones, nunca resultados. El servidor valida emisor, vida, cadencia y arma.
2. **El cliente propio no espera.** Predice su movimiento y dibuja su bala al instante. Si el servidor discrepa, corrige.
3. **Lo que no puedes ver no se te envía**, por ejemplo, tras una pared. La niebla la impone el servidor.
4. **Una sola versión de cada regla.** El movimiento es el mismo código en servidor y cliente.
5. **Fallar pronto y con un mensaje claro** si falta una dependencia.

---

## 2. Capas

| Capa | Carpeta | Qué contiene |
|------|---------|--------------|
| Arranque | `scripts/Core/Master.cs` | Argumentos y cambio de escena |
| Sistemas | `scripts/Systems/` | Orquestan: sesión, aparición, enemigos |
| Modos | `scripts/Modes/` | Reglas de cada modo y el sorteo. Los que tienen algo que coger o tomar en el mapa parten de `ObjectiveMode` |
| Armas | `scripts/Weapons/` | Datos, cadencia y daño. Valores en `resources/weapons/` |
| Entidades | `scripts/Entities/` | Objetos del mundo con estado: Player, Enemy, Bullet |
| Componentes | `scripts/Components/` | Piezas de una entidad: input, control, visuales |
| Cuenta y salas | `scripts/Online/` | Sesión, amigos, sala, pases y servidores en reserva |
| Netcode | `scripts/Netcode/` | Predicción, interpolación, historiales y mensajes |
| Infraestructura | `scripts/Core/` | Conexión, reloj y utilidades |

**Comunicación**

| Dirección | Mecanismo |
|-----------|-----------|
| Sistema → Sistema | Referencia directa |
| Sistema → Entidad | Llamada a método |
| Entidad → Sistema | **Señales** |
| Entidad → Entidad | Nunca directa, siempre a través de un sistema |

**Escena de partida** (`scenes/systems/GameSession.tscn`): `Managers/` (estado, reloj, sistemas y spawners), `World/Level`, `World/Entities/{Players,Enemies,Bullets}` y `UI/`.

---

## 3. Modelo de red

60 ticks por segundo. Qué viaja y cómo:

| Dato | Mecanismo |
|------|-----------|
| Inputs | Mensaje propio no fiable, cada tick |
| Posición, velocidad y apuntado | Snapshot propio no fiable, distinto para cada jugador |
| Disparos, daño y muertes | Mensaje propio fiable |
| Vida, marcador, tiempo y estado de partida | `MultiplayerSynchronizer` |
| Alta y baja de entidades | `MultiplayerSpawner` |

Todo lo que ocurre cada tick pasa por `NetcodeSystem`: en el servidor aplica comandos y envía estado; en el cliente predice y coloca a los demás. Las balas no son nodos: las simula `ProjectileSystem`.

### 3.1 Inputs

- Cada input lleva su **tick**, movimiento, apuntado, arma, si dispara en ese tick y el **tick de los rivales que se veían** en pantalla.
- Cada paquete repite los **8 últimos**. Hay que perder 8 seguidos para que falte uno.
- El servidor los guarda por tick y aplica **exactamente uno por tick**. Los que llegan tarde o demasiado adelantados se descartan.
- **Si falta uno**, repite el último movimiento pero no dispara. Si el cliente había hecho otra cosa, la reconciliación lo corrige.

### 3.2 Snapshots

- Uno por tick y jugador. Lleva el tick del servidor y el margen con el que llegan sus inputs.
- Si se pierde o llega desordenado no se reenvía: el siguiente lo sustituye.
- La posición propia viaja sin redondear, para no provocar correcciones. La de los demás se puede comprimir.

### 3.3 Reloj

El cliente va **por delante** del servidor, lo justo para que sus inputs lleguen a tiempo. En cada snapshot el servidor le dice cuántos ticks de margen le sobran. Si en algún momento faltan, el cliente ejecuta un tick extra; si sobran durante unos segundos, se salta uno. Si se aleja mucho, por ejemplo al conectar, salta de golpe.

ENet, por defecto, tira paquetes sin acuse cuando nota que la red tarda de repente: hasta 31 de cada 32, durante segundos. Aquí está quitado (`NetworkSystem.KeepEveryPacket`): un tirón al cargar el mapa dejaba al servidor sin comandos y a los clientes sin snapshots al empezar.

Los rivales se dibujan **un poco por detrás** del último snapshot, con un reloj propio. Los dos márgenes, el de los comandos y el de los rivales, los lleva `Cushion`: se quedan en lo mínimo que cada conexión necesita en su peor momento reciente.

### 3.4 Predicción, interpolación y compensación

- **Predicción**: el cliente aplica su input al momento y guarda el resultado por tick. Al llegar el snapshot compara ese mismo tick; si difiere en más de 0,5 px, coloca la posición del servidor y vuelve a simular los inputs posteriores.
- **Interpolación**: los rivales se colocan entre dos estados conocidos.
- **Compensación**: el servidor comprueba la bala contra la posición que veía el tirador, con un límite de 21 ticks ([D1](./decisions.md)). El retraso con el que veía lo declara el cliente en cada orden; `ViewDelay` lo deja en lo que cuadra con el viaje que mide ENet y con la antelación con que llegan sus órdenes (`CommandQueue.Spare`), sin saltos, y todo lo que rebobina usa ese. `tools/delay-cheat.sh` lo prueba con clientes que mienten (`--cheat-delay`). Los choques entre personajes miran igual hacia atrás, con un límite de 45: el del disparo se queda corto en conexiones lentas y separaría al servidor de la predicción.

> **Los paquetes se guardan al llegar y se procesan dentro de `_PhysicsProcess`.** Fuera de él, `MoveAndSlide` usa el tiempo de render y la resimulación avanza de menos.

**Medido** en el juego con `tools/netcode-bench.sh` (tres bots, 35 s, jitter de 5 ms y 2 % de pérdida): ninguna corrección ni hueco de interpolación con 50, 100 y 150 ms de ida y vuelta. En partidas de Deathmatch con paredes y cuatro bots, a 100 ms, hay como mucho una corrección de 5 px por jugador. Con 8 clientes en una partida entera (`tools/match8.sh`, 100 ms, 2 % de pérdida, 29-12-2026): cada cliente recibe unos 40 kbps y envía 34; el servidor envía 322 kbps y recibe 257; un tick le lleva 1,2 ms de media, con un máximo aislado de 73 ms en un Mac que ejecutaba también a los 8 clientes. `F1` muestra estas medidas en la partida.

La mala red simulada (`--sim-rtt`, `--sim-jitter`, `--sim-loss`) afecta a inputs y snapshots, no a lo que replica Godot.

### 3.5 Ancho de banda

Estimación, no medición: incluye unos 40 bytes por paquete de cabeceras (IP, UDP y ENet). Se medirá con 8 clientes en [#60](https://github.com/rubenhig/ZombieBox/issues/60).

| Escenario | Contenido | Por cliente |
|-----------|-----------|-------------|
| Subida, cualquier modo | 8 inputs de 8 bytes, 60 Hz | ~55 kbps |
| Bajada, Deathmatch con 8, sin comprimir | 8 jugadores de 16 bytes, 60 Hz | ~85 kbps |
| Bajada, Deathmatch con 8, comprimido | 7 rivales de 8 bytes, 60 Hz | ~55 kbps |
| Bajada, Zombies con 4 y 100 enemigos | Enemigos de 7 bytes a 20 Hz, jugadores a 60 Hz | ~170 kbps |

El servidor sube unos 0,7 Mbps en una partida de 8 sin comprimir. Es asumible, así que **se empieza sin comprimir**. Con muchos zombies sí hace falta bajar su frecuencia: 100 enemigos a 60 Hz serían unos 350 kbps por cliente. Ningún paquete debe pasar de unos 1200 bytes, para no fragmentarse.

---

## 4. Sesión y modos

```
Sala --> Sorteo --> Partida --> Resultados --> Sorteo --> ...
```

| Estado | El mundo | Pasa al siguiente cuando |
|--------|----------|--------------------------|
| `WaitingToStart` | Congelado | Hay suficientes jugadores |
| `Drawing` | Congelado | Pasan 6 s. Con el modo fijado (`--mode`) no hay sorteo |
| `Playing` | Activo | Lo deciden las reglas del modo |
| `GameOver` | Congelado | Pasan 15 s o alguien lo pide. Sin sorteo, solo si alguien pide revancha |

- Solo el servidor cambia de estado. Los clientes lo leen y actualizan la interfaz.
- Quien entra con la partida empezada aparece al momento o, en Último en pie, en la siguiente ronda. Quien se va deja de contar.
- Si se van todos, el servidor vuelve a la sala.

**Modos** ([D4](./decisions.md)): `SessionSystem` gestiona conexiones y ciclo sin saber a qué se juega. Una clase base `GameMode` define mapa, inicio, respawn, puntuación, daño permitido y final. La implementan `DeathmatchMode`, `LastStandingMode` y `ZombiesMode`, y solo Zombies usa `WaveSystem`.

**Sorteo**: `Raffle` elige modo y mapa según cuánta gente hay, sin repetir la última combinación. Viajan juntos en `GameStateManager.Setup`, y cada cliente carga el mapa durante el sorteo.

**Bots** (`--bots N`): completan la sala hasta N jugadores. Los mueve el servidor con `BotControls`, solo apuntan a quien verían en su pantalla y reciben los mismos ruidos aproximados que una persona en su sitio. Ceden el puesto a quien entra.

**Qué sabe cada uno** ([D7](./decisions.md)): `Sight` junta paredes, mirada, alcance, humo y ceguera en una sola cuenta. La usan el servidor para decidir qué envía, los bots, el dibujo y la comprobación de los clientes.

**Aparatos y bidones**: los gestionan `GadgetSystem` y `BarrelSystem`, y `NetcodeSystem` cuenta a cada jugador solo lo que ve. `GadgetSystem` da lo que hay que dibujar como datos (`Clouds`, `Flights` y `Aiming`), sin depender de cómo se dibuje. Las cegadoras van aparte, en `FlashSystem` (`Flights`, `Pops`, `Blindness` y `BlindedPlayers`), con la regla en `Flash` y su red en `NetcodeSystem.Flash.cs`. Dónde cae todo lo dice `GadgetRules.Landing`.

**Avisos de haber dado**: `SessionSystem.Struck` los enseña (`HitMarks`) y los hace sonar (`HitKindInfo`). Lo que no se sabe por las balas propias lo manda el servidor en `NetcodeSystem.Hits.cs`. `PROBE=throws3d` y `PROBE=hits3d` en `tools/gadgets3d.sh` sacan imágenes de los lanzamientos y de cada aviso.

**Marcas**: las reglas están en `Marks.cs`, el gesto de la tecla en `MarkGesture`, y en `NetcodeMarks.cs` el servidor decide qué se ha señalado y lo cuenta solo al equipo. `MarkSystem.All` da lo que hay que dibujar (sitio, tipo, texto, autor y vida) y `MarkSystem.Wheel`, la rueda. `MarkOverlay` escribe lo que dicen sobre la pantalla y pone las flechas del borde, en 2D y en 3D; el aro del suelo en 3D es de `Gadgets3D`.

**Zombies más alocado**: `ChainReactions` (`scripts/Zombies/Chains.cs`) reparte en el tiempo las explosiones que provocan otras, como mucho una de un zombie cada 4 ticks, y recuerda de quién es cada cadena. `DollSystem` lleva los muñecos; para dibujarlos da `Flights` y `Playing`. Las granadas del lanzagranadas son balas que rebotan (`WeaponData.Bounces`) y salen con las demás en `ShownBullets`. En 3D dibuja todo eso `Wild3D`. Una granada frena según su edad y nada más: por eso quien la descubre a medio camino la mueve igual que el servidor.

**Mapas**: `TextLevel` construye el mapa desde un texto editable en el inspector (`#` pared, `S` aparición, `X` bidón) y une las paredes en rectángulos, para que nadie se enganche en las juntas.

---

## 5. Entidades

Una entidad tiene estado, física y señales. No conoce a los sistemas ni la interfaz.

| Componente de Player | Servidor | Cliente dueño | Otros clientes |
|----------------------|:---:|:---:|:---:|
| `PlayerInput`: convierte los controles en comandos | | Sí | |
| `PlayerController`: aplica el movimiento | Sí | Sí, al predecir | |
| `PlayerController`: dispara y cambia de arma | Sí | | |
| `PlayerVisuals`: sprites y animación | | Sí | Sí |

Los demás jugadores y los enemigos los coloca `NetcodeSystem`. En un jugador, un mismo proceso hace de servidor y de cliente dueño.

**Armas y daño** ([D4](./decisions.md) y [D5](./decisions.md)): cada arma es un recurso `WeaponData`; un único `WeaponHolder` las dispara todas. Si un arma frena al disparar, sale de los ticks de sus disparos y se aplica en `PlayerController.Move`, igual al predecir y al repetir. El daño pasa siempre por `DamageInfo` y el modo decide si vale. Las bajas se cuentan al morir la víctima.

### Dependencias

- Referencias a nodos hijos con `[Export]` asignado en el editor, no con rutas escritas en código.
- Las entidades no buscan ni reciben sistemas: `NetcodeSystem` les pasa el comando de cada tick.
- En `_EnterTree` solo se tocan propiedades propias. Los hijos, en `_Ready`.
