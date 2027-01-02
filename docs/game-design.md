# ZombieBox - Game Design Document

> **Versión**: 4.0
> **Última actualización**: Diciembre 2026
> **Estado**: Documento vivo. El orden de trabajo está en [roadmap.md](./roadmap.md)

---

## 1. Resumen y Visión

### Elevator Pitch

**ZombieBox** es un shooter top-down online para jugar con amigos en partidas cortas, con varios modos sobre la misma base: un CoD top-down e indie. Te mueves, apuntas y disparas igual en todos; lo que cambia son las reglas. Unas veces os cazáis entre vosotros y otras sobrevivís juntos a los zombies, aunque cada uno mire por lo suyo.

### Pilares

1. **Disparar se siente justo.** El online va fino también con latencia. Sin esto, lo demás no importa.
2. **Rápido de manos, tenso de cabeza.** El control es inmediato, pero no ves lo que hay detrás de las paredes, y asomarse es una decisión.
3. **La historia la ponen los jugadores.** Revanchas, traiciones y sacrificios que se cuentan después.
4. **Todos con las mismas herramientas.** Gana quien juega mejor, no quien lleva más horas ni quien paga.

### Inspiración

**Call of Duty** por la idea de varios modos sobre un mismo núcleo y por la economía de su modo Zombies. **Boxhead** por la vista top-down, las oleadas y la simplicidad. **Left 4 Dead**, **Among Us** y **Fall Guys** por los momentos sociales.

### Público objetivo

Grupos de amigos que buscan partidas rápidas, fáciles de entender e impredecibles. Jugar con desconocidos llega después, con el matchmaking.

### Plataforma

- **PC con juego cruzado** entre Windows, macOS y Linux.
- **Teclado y ratón**, con soporte de mando después.
- **Móvil** se evalúa cuando el Deathmatch funcione, empezando por Zombies: en PvP el ratón tiene demasiada ventaja sobre la pantalla táctil.

Para no cerrar esa puerta, los controles van separados de la lógica del personaje, la interfaz debe poder escalarse y el consumo de red debe ser moderado.

---

## 2. Ambientación

### Premisa

ZombieBox es, literalmente, una caja. Un espacio de contención donde criaturas — resultado de experimentos fallidos — son liberadas en oleadas. Los jugadores están ahí dentro. Nadie sabe exactamente por qué. Nadie pregunta demasiado.

Esta premisa sirve a dos propósitos: justifica la variedad de enemigos (son experimentos, cada uno puede ser distinto) y da libertad total de diseño (si algo no tiene sentido, la caja lo permite). El tono es desenfadado, sin pretensiones narrativas. El contexto existe para dar color, no para ser el foco.

### Tono

Semi-cartoon con humor negro ligero. Violencia estilizada (no gore realista). El juego no se toma en serio y no espera que el jugador lo haga. Los eventos absurdos (perseguir a tu amigo con una infección, empujarlo hacia los zombies "sin querer") encajan con el tono.

---

## 3. Base Común

Todo lo de esta sección funciona igual en todos los modos.

### 3.1 Movimiento

8 direcciones con WASD. Rápido, sin inercia ni retrasos. Moverse es la forma de esquivar: no hay dash ni voltereta. Los jugadores **colisionan entre sí** y no pueden atravesarse.

### 3.2 Apuntado y disparo

El personaje mira hacia el cursor, sin ayuda de apuntado: si el ratón está sobre alguien a la vista se le apunta a él, sea a la cabeza o a los pies, pero a su lado no atrae. Se dispara con el click izquierdo, con una cadencia propia de cada arma. Las balas son proyectiles visibles que se pueden esquivar.

**Apuntar**: con clic derecho o Shift vas al 55 % de velocidad, la dispersión se queda en la mitad y la vista se adelanta hacia el cursor. Entra en 0,15 s. Compensa de lejos; de cerca es mejor seguir moviéndose ([D5](./decisions.md#apuntar)).

Cómo se resuelve en red: [decisión D1](./decisions.md).

### 3.3 Visión y niebla de guerra

La cámara muestra el mapa completo a tu alrededor, pero **solo ves lo que no queda tapado por una pared**. La zona sin visibilidad se oscurece, de modo que se distingue de un vistazo qué controlas y qué no:

- El terreno oscurecido se reconoce.
- Los enemigos que hay en él no se muestran.
- Se ve todo alrededor, también a la espalda. Se sorprende a alguien con las paredes, no por pillarlo de espaldas, y los pasos de quien está detrás de una se oyen si se mueve.
- Un arco rojo indica de dónde viene cada disparo que recibes.

La regla es la misma en todos los modos. Los compañeros comparten visión. Los disparos se oyen siempre, salvo los de la silenciada, y los pasos, solo de cerca. Detalles en la [decisión D2](./decisions.md).

### 3.4 Armas

Cada arma cambia cómo disparas sin cambiar cómo te mueves ni apuntas.

| Arma | Disparo | Particularidad |
|------|---------|----------------|
| **Pistola** | Semi-automático, un proyectil | Precisa y siempre a mano, pero elimina más lento que una principal en su distancia |
| **Metralleta** | Automático, ráfaga rápida | La mejor de cerca sin dejar de moverse. De lejos se dispersa |
| **Escopeta** | Semi-automático, cono de 8 proyectiles | Devastadora de cerca, inútil de lejos |
| **Rifle** | Semi-automático, lento y muy rápido de bala | Dos impactos bastan, pero solo es preciso si te paras |
| **Silenciada** | Automático, poco daño por bala | Quien no te ve no sabe que disparas ni desde dónde. Necesita más impactos |
| **Ametralladora pesada** | Automático, 60 balas | Cierra un paso o barre el humo. Te frena al disparar y tarda en recargar |
| **Lanzacohetes** | Semi-automático, proyectil con explosión de área | Daño masivo pero **puede matar a compañeros** en los modos con fuego amigo |

**Solo se llevan dos encima.** En el multijugador, cada uno elige **una principal** en «Personalizar» y todos llevan la pistola: así nadie cubre todas las distancias y hacen falta los aparatos y los compañeros ([D5](./decisions.md)). En Zombies se empieza con la pistola y se compran. La principal se puede cambiar durante la partida, pero vale desde la siguiente vida. El lanzacohetes queda para Zombies: en el multijugador premiaría disparar sin apuntar.

### 3.5 Daño, equipos y fuego amigo

Todo daño tiene un autor. Cada modo define quién puede dañar a quién: en Deathmatch, todos a todos; en Zombies, solo las armas de área dañan a compañeros.

### 3.6 Controles

| Input | Acción | Modos |
|-------|--------|-------|
| WASD | Moverse | Todos |
| Ratón | Apuntar | Todos |
| Click izquierdo | Disparar (mantener en automáticas) | Todos |
| 1, 2 o la rueda | Cambiar de arma | Todos |
| R | Recargar | Todos |
| Clic derecho o Shift | Apuntar con el arma, manteniendo o alternando | Todos |
| Q y F | Aparatos: un toque lanza al cursor; mantener enseña antes dónde cae, y clic derecho cancela | Todos |
| E | Comprar, abrir puertas y reanimar | Zombies |
| T | Marcar: un toque señala lo que hay bajo el cursor y mantener abre la rueda de mensajes | Con compañeros |

Son las teclas normales: cada uno puede moverlas en bloque o cambiarlas ([D6](./decisions.md)).

---

## 4. Modos de Juego

| Modo | Jugadores | Qué es | Orden |
|------|-----------|--------|-------|
| **Deathmatch** | 2-8 | Todos contra todos | 1º, en versión mínima |
| **Zombies** (Endless) | 2-4 | Cooperativo por oleadas | 4º |
| **Último en pie** | 2-8 | Rondas a una vida, con aparatos | 2º |
| **Duelo por equipos** | 2 contra 2 a 4 contra 4 | Deathmatch en dos equipos que comparten lo que ven | 3º |
| **Híbridos** | Por definir | Infección, Traidor | Futuro |

**Por qué Deathmatch primero**: necesita poco contenido y pone a prueba lo más difícil, que disparar a otro jugador se sienta bien con latencia. Zombies se construye después sobre una base ya probada.

Cada modo define: condición de victoria, respawn, cómo se consiguen las armas, quién puede dañar a quién, puntuación y elementos propios del mapa.

---

## 5. Multijugador

Jugador contra jugador, **sin zombis**: los zombis tienen su propio modo. Se gana usando mejor el terreno, el ruido y el engaño.

**Regla para todo lo que se añada**: se aprende en un minuto. La profundidad sale de cuándo y dónde se usan las cosas, no de lo difícil que sea hacerlas.

De 5.1 a 5.3, el Deathmatch mínimo, el primer modo que se construyó. Si no divierte con esto, añadir contenido no lo arreglará.

### 5.1 Reglas

| | |
|---|---|
| **Jugadores** | 2-8, todos contra todos |
| **Victoria** | Más bajas al acabar el tiempo, o primero en llegar al límite |
| **Armas** | Una principal a elegir entre metralleta, escopeta, rifle, silenciada y ametralladora pesada, y la pistola |
| **Muerte** | Reapareces lejos de los enemigos, con una breve invulnerabilidad que se pierde al disparar |
| **Marcador** | Bajas y muertes, visible durante la partida |
| **Final** | Resultados y revancha sin salir del servidor |

**Valores de partida**, para ajustar jugando: 100 de vida, 5 minutos o 15 bajas, 3 segundos para reaparecer y 2 de invulnerabilidad. Los valores de armas están en la [decisión D5](./decisions.md).

### 5.2 Mapa

Los hay de dos tamaños, y cada uno pide jugar de otra manera:

| Mapa | Gente | Carácter |
|---|---|---|
| **Almacén** | 3-8 | Variado, el de referencia |
| **Mercado** | 3-8 | Puestos sueltos: muchas esquinas y nunca se está del todo a cubierto |
| **Oficinas** | 3-8 | Habitaciones con varias puertas y un pasillo central |
| **Calle Mayor** | 4-8 | Para equipos. Una calle de mentira: coches en medio, tiendas a los lados y callejones por detrás |
| **Estación** | 4-8 | Para equipos. Una estación de mentira: se cruza por dentro del tren o rodeando por las taquillas o la oficina |
| **Patio** | 2-4 | Abierto en el centro |
| **Pasillos** | 2-4 | Líneas largas y puertas |
| **Cruce** | 2-4 | Cuatro esquinas cerradas; el camino corto pasa por el centro |

Todos tienen paredes que cortan la visión y al menos dos rutas para llegar a cualquier punto. Sin callejones sin salida, para que se pueda flanquear y huir. En los de 8, nadie ve a un rival al empezar por equipos. Si varios salen del mismo punto, se colocan al lado, nunca dentro de una pared. `test/MapTest.cs` lo comprueba en cada mapa.

**Calle Mayor y Estación** se han hecho para jugar por equipos con aparatos. Son iguales para los dos lados (girando el mapa media vuelta) y desde ningún punto se ve más de una cuarta parte. Cada sitio tiene un nombre para avisarse, guardado en el propio mapa (`Places`):

- **Calle Mayor**: el equipo del *portal* contra el del *garaje*. Lo más corto es la calle, 10 s entre el *autobús*, la *plaza* y el *camión*: tramos largos, con coches para avanzar por pasos. Las tiendas cuestan 2 o 3 s más: *panadería*, *bar* y *farmacia* a un lado; *banco*, *peluquería* y *ferretería* al otro. Detrás quedan el *callejón* y la *obra*. El humo sirve para salir de la base y para cruzar la plaza; la cegadora, para entrar en una tienda.
- **Estación**: el equipo del *vestíbulo* contra el de la *sala de espera*. Por dentro del *tren* se tarda 12 s, a corta distancia. Rodear por las *taquillas* y la *cafetería*, o por los *tornos*, la *oficina* y el *almacén*, cuesta 1 s más. Los dos *andenes* son los tramos largos, y las puertas del tren, los pasos que abre un humo. Quedan la *salida*, la *consigna* y los *aseos*.

Planos: [Calle Mayor](maps/CalleMayor.png) y [Estación](maps/Estacion.png).

`tools/map_report.py` mide cualquier mapa: cuánto se ve desde cada casilla, tramos largos y cortos, rutas entre bases, segundos hasta el primer contacto y equilibrio entre lados. Con `--draw carpeta` guarda un plano. Conviene pasarlo antes de dar por bueno un mapa. Después, `MAP=street tools/gadgets-measure.sh` juega partidas enteras con bots en todos los modos y dice cuánto duran, qué parte del mapa se pisa y dónde se atasca alguien.

### 5.3 Fuera de esta versión

Armas repartidas por el mapa, equipos, progresión y matchmaking.

### 5.4 Último en pie

*Una vida, la caja se encoge, gana el último en pie.*

| | |
|---|---|
| **Jugadores** | 2-8, todos contra todos |
| **Preparación** | 5 segundos para moverse, sin disparos ni daño; de los aparatos, solo se puede poner la cámara. Siempre los mismos, sea cual sea la carta |
| **Ronda** | Una vida. La caja empieza a cerrarse a los 40 segundos y termina a los 100 |
| **Fuera de la caja** | Se pierde vida poco a poco |
| **Victoria** | Un punto por ronda para el último en pie. Gana quien llegue a 5 |
| **Empate** | Si caen a la vez, nadie puntúa |
| **Al caer** | Sigues la ronda con la vista de alguien vivo, y una ventana repite sin niebla cómo te han eliminado, tal como lo vio quien lo hizo. Se quita con un clic |

#### Cartas

La primera ronda es normal. En cada una de las siguientes hay un 50 % de que salga una carta, que cambia una regla para todos y se anuncia durante la preparación. No sale dos veces seguidas la misma.

| Carta | Qué cambia |
|---|---|
| **Solo pistolas**, **Escopetas**, **Duelo a distancia** | Todos con esa arma (pistola, escopeta o rifle) |
| **A oscuras** | Solo se ve a 420 px. El servidor no envía a quien está más lejos |
| **Manos vacías** / **Doble ración** | Sin aparatos, o dos usos de cada uno |
| **Con prisa** | La caja tarda un 40 % menos en cerrarse |
| **De cristal** | Todos empiezan con la mitad de vida |

Son datos (`scripts/Modes/RoundCard.cs`): añadir una no obliga a tocar el modo. `--card dark` la fija para probarla.

### 5.5 Aparatos

Hay tres y se llevan dos distintos, que se eligen en **Personalizar** (de entrada, humo y cegadora). Están los tres en todos los modos entre jugadores. En Zombies todos llevan el humo y el muñeco, que es solo de ese modo ([6.4](#64-cómo-se-consiguen-las-armas)). Cuándo vuelve uno gastado:

| Modo | Vuelve |
|---|---|
| Con reaparición (Deathmatch, equipos y objetivos) | Cuando acaba su efecto, más 30 s el humo y la cegadora y 40 s la cámara. Si la rompen, cuenta desde entonces |
| Último en pie | En la siguiente ronda |
| Zombies | En la siguiente oleada |

La espera es del hueco: no la saltan morir, cambiar de aparato ni salir y volver. Bajo el icono se lee cuándo vuelve. Lo saben su dueño y sus compañeros, nunca un rival.

Todos se usan igual: un toque lo lanza a donde señala el cursor, hasta 450 px y **por encima de las paredes**. Mantener la tecla enseña antes hasta dónde llega y dónde cae, y sale al soltarla. Si se señala una pared, cae en el hueco libre más cercano; nunca fuera del mapa ni en una zona de Zombies cerrada. Actúan medio segundo después, para que dé tiempo a reaccionar.

| Aparato | Qué hace |
|---|---|
| **Humo** | Una nube de 130 px de radio durante 8 segundos. Corta la vista, pero no las balas: a través de ella solo se ve a menos de 80 px, y los dos por igual ([D7](./decisions.md)) |
| **Cegadora** | Cae y estalla medio segundo después. A quien la tuviera delante a menos de 350 px y sin nada en medio, le deja ver solo a 170 px durante 1,2 segundos. Se evita dándole la espalda o cubriéndose |
| **Cámara** | Ve 320 px a la redonda durante 40 segundos, y lo que ve lo sabe todo el equipo. No atraviesa paredes ni humo, pita a los rivales cercanos y se rompe de un disparo. Una por jugador; se puede poner en la preparación ([D7](./decisions.md)) |

**Entre ellos**:

- El humo tapa lo que ve una cámara.
- La cegadora apaga 5 s las cámaras a menos de 350 px y sin nada en medio, también las propias. No ciega a los compañeros de quien la lanza; a él, sí.
- Un cegado no ve nada por sus cámaras ni por sus compañeros.
- Si la cegadora cae dentro de una nube, la deshace y no ciega ni apaga nada. Así el humo también tiene quien le gane.

**Saber que has dado**: junto a la mirilla y con su sonido, distinto según con qué ([D7](./decisions.md)).

| Con qué | Qué se ve |
|---|---|
| Una bala | Un aspa blanca |
| Una bala que elimina | Un aspa roja, más grande |
| Una explosión tuya: bidón, granada, cohete o muñeco | Un estallido de rayos naranja |
| Tu cegadora | Un ojo tachado y a cuántos rivales, aunque no los veas |

**Bidones**: cuatro fijos en Almacén y en Mercado, que vuelven en cada ronda. Cubren de las balas, pero dejan ver. Con 40 de daño explotan: hasta 110 en 170 px, también a quien disparó, y hacen estallar a otros. Una pared protege.

Los valores son de partida y se ajustan jugando.

### 5.6 De la sala a la partida

La meta es un solo botón: eliges con zombis o sin zombis, la sala se rellena, **se sortea el modo y luego el mapa**, y al acabar vuelve a girar con el mismo grupo. Cambia en cada partida, no en cada ronda, porque la estrategia necesita que conozcas el mapa. Rellenar con bots va antes que con desconocidos, que exige cuentas y mucha gente conectada.

---

## 6. Zombies

### 6.1 Reglas del modo

> En este modo la vida se cuenta en **corazones**: 3 al empezar. Cada uno equivale a 34 puntos de la escala común de 100 ([D5](./decisions.md)).

2-4 jugadores cooperan para sobrevivir oleadas infinitas. No hay victoria: el objetivo es llegar lo más lejos posible.

| | |
|---|---|
| **Jugadores** | 2-4 (cooperativo) |
| **Duración** | Hasta que todos mueran |
| **Oleadas** | Infinitas, dificultad progresiva |
| **Objetivo** | Sobrevivir el mayor número de oleadas |
| **Derrota** | Todos los jugadores muertos (heridos sin revivir cuentan) |
| **Eventos** | Se activan aleatoriamente o en oleadas predefinidas |
| **Economía** | Puntos individuales por kills, wall buys, mystery box, perks, puertas |

### 6.2 Core Loop

```
Empieza oleada
    → Sobrevivir: moverse, disparar, esquivar
    → Ganar: cada kill da puntos (moneda individual)
    → Decidir: ¿gasto en arma, abro puerta, compro perk?
    → Reaccionar: evento de oleada cambia la dinámica
    → Oleada termina
    → Pausa breve (reposicionarse, comprar, prepararse)
    → Siguiente oleada (más difícil, posible evento nuevo)
    → Repetir hasta que todos mueran
```

Lo que el jugador hace segundo a segundo es simple: moverse y disparar. Lo que hace que cada segundo sea distinto es el contexto: quién tiene qué arma, quién ha gastado sus puntos en qué, qué zona del mapa está abierta, qué evento ha caído, y qué están haciendo los demás jugadores.

### 6.3 Economía de Puntos

Matar zombies da puntos. Los puntos son individuales — cada jugador tiene los suyos. Los puntos son la moneda para todo: comprar armas, abrir puertas, comprar perks. No se comparten automáticamente.

Esto es el motor de tensión social del juego. Cada punto que gastas es un punto que no tienes para otra cosa. ¿Compras la metralleta para ti o abres la puerta para que el equipo avance? El juego no te dice qué hacer — te obliga a elegir.

Una baja da entre 60 y 250 puntos ([tabla](#610-enemigos)). En la primera oleada, entre dos, salen unos 300 por persona: la primera compra llega en la segunda o la tercera. Se compra con `E` y el precio siempre está a la vista.

### 6.4 Cómo se consiguen las armas

Se empieza con la pistola. Las armas se obtienen de dos formas:

**Wall Buys**: ubicaciones fijas en las paredes del mapa. Cada una vende un arma concreta a un precio conocido. Siempre están ahí, siempre cuestan lo mismo. Son la opción segura y predecible.

**Mystery Box**: una caja que aparece en una ubicación del mapa. Pagas un precio fijo y te da un arma aleatoria — puede ser mejor o peor que lo que tienes. Es más cara que una wall buy, pero es la única forma de conseguir ciertas armas. La Mystery Box puede cambiar de ubicación tras cierto uso.

Se llevan **dos armas** como mucho: una tercera sustituye a la que se tiene en la mano.

| Dónde | Qué | Precio |
|---|---|---|
| Sala inicial | Escopeta | 600 |
| Izquierda | Metralleta | 700 |
| Derecha | Rifle | 900 |
| Caja misteriosa | Metralleta, escopeta, rifle, **lanzacohetes** o **lanzagranadas**; los dos últimos solo salen aquí | 600 |

La caja tiene tres sitios. A partir del tercer uso, la mitad de las veces se va a otro.

**Lanzacohetes**: 170 de daño en 150 px, dos cohetes y 2,6 s de recarga. A quien dispara y a sus compañeros les quita hasta dos corazones.

**Lanzagranadas**: 120 de daño en 140 px, cuatro granadas y 2,8 s de recarga. Rebotan en las paredes, van frenando y revientan al dar a un zombie o al segundo y medio. Hieren a los compañeros igual que los cohetes.

**Explosiones en cadena**: hay 17 bidones por el Laboratorio y vuelven con cada oleada. Lo que revienta por otra explosión, bidón o zombie explosivo, espera un momento, así que se ve correr la cadena. Toda ella es de quien la empezó: suyas son las bajas y, desde tres explosiones, 25 puntos por cada una. También hiere a los compañeros, pero como mucho dos corazones por cadena, y a quien le da se le dice de quién era.

**Muñeco**: el aparato propio de Zombies, junto al humo. **Uno por oleada** para cada uno, sin guardar los que no se usan. Se lanza como el humo. Su música atrae durante 5 segundos a los zombies que estén a menos de nueve casillas de camino, que no atacan mientras, y luego explota: 120 de daño en 160 px, también a compañeros. Si el evento tiene a todos detrás de alguien (imán, zona de sacrificio), no les hace efecto. Es gratis para que se pruebe desde la primera oleada y no compita con puertas, armas y ventajas; lo que se decide es cuándo gastarlo.

Cualquier jugador puede comprar la misma arma de una wall buy — no es exclusiva. El conflicto social no viene de "te la quito" sino de "¿gasto mis puntos en esto o en otra cosa?".

### 6.5 Perks

Máquinas repartidas por el mapa que venden mejoras permanentes (duran toda la partida, se pierden al morir). Cada perk tiene una ubicación fija, lo que obliga a moverse a zonas concretas del mapa para comprarlo — exponiéndote.

**Principio de diseño**: los perks mejoran tu capacidad individual pero comprarlos requiere puntos que podrían usarse en beneficio del equipo (abrir puertas). Un jugador con todos los perks pero que no ha abierto ninguna puerta ha elegido su supervivencia sobre la del grupo.

| Ventaja | Qué hace | Precio | Dónde |
|---|---|---|---|
| **Blindaje** | Dos corazones más | 1500 | Arriba |
| **Munición pesada** | 50 % más de daño | 1500 | Arriba |
| **Manos rápidas** | Recarga en poco más de la mitad de tiempo | 1000 | Derecha |
| **Zapatillas** | Un 15 % más de velocidad | 1000 | Izquierda |
| **Botiquín** | Reanima el doble de rápido y sin perder un corazón | 800 | Sala inicial |

**Tres a la vez** como mucho. Son datos: `scripts/Zombies/Perks.cs`.

### 6.6 Puertas y Progresión del Mapa

El mapa empieza parcialmente cerrado. Los jugadores comienzan en una zona inicial pequeña. Las puertas bloquean el acceso a nuevas zonas que contienen wall buys, perk machines, la Mystery Box y más espacio para maniobrar.

Abrir una puerta cuesta puntos del jugador que la compra, pero el beneficio es para todos. Esta es la decisión social más recurrente del juego: cada puerta es una negociación implícita. "¿La abres tú o la abro yo?" "Yo ya abrí la última." "Pues yo me voy a comprar Juggernog."

**Laboratorio**: sala inicial, izquierda, derecha y arriba, con cinco puertas. Las dos laterales cuestan 750, la de arriba 1000 y las que unen los lados con arriba, 500: abrirlas todas crea un circuito para escapar. De las salas cerradas no salen enemigos, así que abrir también trae más frentes. El mapa entero, con sus tiendas, es un texto (`scenes/modes/Laboratorio.tscn`).

### 6.7 Mecánicas Sociales Permanentes

Estas mecánicas están siempre activas. Son las que definen la identidad del juego desde el primer minuto.

**Body Blocking**: los jugadores colisionan entre sí. No puedes atravesar a un compañero. En un pasillo estrecho, eres su escudo... o el que le bloquea la salida. Con el mapa progresivo de puertas, los cuellos de botella son frecuentes. Los momentos de "¡Quita de en medio que no paso!" son constantes.

**Economía Individual como Recurso Escaso**: los puntos son individuales. No se comparten. Todo cuesta puntos: armas, perks, puertas. Cada compra personal es una renuncia a contribuir al equipo. El recurso escaso no son los objetos — son tus puntos y cómo decides gastarlos. El jugador que se compra todo para sí mismo sobrevive mejor... hasta que necesita que alguien le abra una puerta o le reviva.

**Fuego Amigo (armas de área)**: las explosiones del lanzacohetes y el área de ciertos power-ups dañan a tus compañeros. No es un toggle: es una propiedad de ciertas armas. Coger el lanzacohetes es una responsabilidad. "Te juro que estaba apuntando al zombie."

**Héroe Caído + Revive con Sacrificio**: cuando un jugador llega a 0 HP, no muere inmediatamente. Cae al suelo en estado herido. Los compañeros pueden acercarse y revivirlo, pero revivir cuesta: le das un corazón de tu propia vida. Si tienes 3 HP, tu amigo revive con 1 y tú te quedas con 2. Si solo te queda 1 de vida, revivirlo te mata a ti. Esto genera los momentos más intensos del juego: el heroísmo real de sacrificarte, o la traición de dejarlo morir porque "no me podía arriesgar".

En números: quien cae aguanta **30 segundos**, se arrastra a un cuarto de su velocidad y no dispara. Los zombies lo ignoran y no choca con nadie. Se le reanima manteniendo `E` a su lado **2,5 segundos** (la mitad con Botiquín) y se levanta con un corazón; mientras lo ayudan no se desangra. Conserva armas y ventajas: solo se pierden al morir. La partida acaba cuando no queda nadie en pie.

### 6.8 Eventos de Oleada

Además de traer más y mejores enemigos, ciertas oleadas traen un evento que cambia la dinámica social de golpe. Llega uno **cada tres oleadas** (la 3, la 6, la 9…), al azar y sin repetir el anterior. Se anuncia en grande con su regla y termina, como tarde, con la oleada. Hacen que cada partida sea distinta.

#### Patata Caliente

El primer mordisco de la oleada "infecta" a un jugador; si en 15 segundos no muerden a nadie, le toca a uno al azar. Aparece un cronómetro de 10 segundos. El infectado puede tocar a un compañero para pasarle la infección (el cronómetro se reinicia para el nuevo infectado). La infección se puede pasar un máximo de 3 veces. El último que la tiene cuando se acaban los pases, explota: cae al suelo, quita hasta dos corazones a los compañeros que tenga cerca y arrasa a los zombies. Por eso también sirve de bomba. Recién recibida no se puede devolver hasta pasado algo más de un segundo. Hace falta ser dos.

El momento: tu mejor amigo te persigue desesperado mientras tú gritas "¡Aléjate de mí!". Los otros dos intentan alejarse de ambos.

#### Zona de Sacrificio

Un círculo aparece en el suelo. Si un jugador permanece dentro, se carga una barra que al completarse (15 segundos) limpia la oleada. Si se queda vacío se descarga poco a poco, a la mitad de velocidad. Mientras estás dentro, los zombies van solo a por ti. Alguien tiene que quedarse dentro y alguien tiene que cubrirle.

El momento: "¡Quédate tú dentro que yo te cubro!" Y de repente vienen demasiados y el que cubría se va corriendo, dejando al otro solo en el círculo.

#### Imán de Zombies

Un objeto aparece en el mapa. Al recogerlo con `E`, el 100% de los zombies del mapa ignoran a los demás y te persiguen exclusivamente a ti durante 15 segundos.

El momento: el jugador heroico que dice "¡Corred a por la munición, yo me los llevo!" O el troll que lo recoge y corre directamente hacia donde están sus amigos escondidos.

#### Luz vs Oscuridad

El mapa se queda a oscuras. Solo se ve un pequeño radio alrededor de cada jugador. Aparece un orbe de luz que un jugador puede recoger con `E`: ve casi tres veces más lejos y el equipo ve lo que él ve, pero mientras lo lleva no puede disparar. Si cae, la luz se queda en el suelo. El equipo tiene que proteger al portador.

El momento: el portador se asusta, sale corriendo, y deja a los demás a ciegas gritando "¡Jaime, vuelve con la luz que no veo nada!".

#### Oleadas con tema

No traen reglas nuevas: cambian quién viene, y con eso lo que conviene hacer. Salen en la **5, la 8, la 11…**, nunca a la vez que un evento ni el mismo dos veces seguidas, y se anuncian igual. En la 5, además, se estrena el demonio: viene uno.

| Tema | Quién viene | Qué cambia |
|---|---|---|
| **Jauría** | Solo corredores, un 30 % menos | Hay que juntarse y cubrirse la espalda |
| **Mudanza** | Un tanque por cada siete zombis, un 10 % menos | Hay que disparar todos al mismo |
| **Fuegos artificiales** (desde la 8) | Un explosivo por cada tres zombis | Son vuestras bombas: dispararles cuando estén rodeados |

Son datos, en `scripts/Zombies/Events/WaveTheme.cs`.

### 6.9 Entre Oleadas

Pausa de 6 segundos. Quien sigue en pie recupera un corazón y quien había muerto vuelve. Los jugadores pueden reposicionarse, comprar en wall buys y perk machines, y prepararse para la siguiente oleada. De momento no hay mecánica activa entre oleadas. En el futuro se contempla añadir votación de suministros o elección de mejoras.

### 6.10 Enemigos

Los enemigos son experimentos fallidos liberados en la caja. Cada tipo tiene un comportamiento distinto. La dificultad escala por combinación de tipos, no por inflar stats. Cada enemigo da puntos al morir.

#### Catálogo

| Enemigo | Cómo se comporta | Cuánto aguanta | Lo peligroso que es |
|---------|-------------------|----------------|---------------------|
| **Zombie básico** | Camina hacia el jugador más cercano. Lento y predecible | 1 golpe lo mata | Daño por contacto. Peligroso en masa |
| **Zombie rápido** | Igual que el básico pero mucho más rápido | 1 golpe | Difícil de apuntar. Te flanquea |
| **Tanque** | Camina lento pero no para. Absorbe mucho daño | 5+ golpes | Daño alto por contacto. Bloquea pasillos |
| **Demonio** | Mantiene distancia y dispara proyectiles | 2 golpes | Te obliga a moverte, no puedes campear |
| **Explosivo** | Carga directo hacia ti y explota al llegar | 1 golpe | Daño masivo de área. Si lo matas cerca, también explota |

| Enemigo | Vida | Velocidad (jugador: 240) | Mordisco | Puntos |
|---|---|---|---|---|
| Zombi | 26 | 115 | 1 corazón | 60 |
| Corredor | 26 | 225 | 1 corazón | 80 |
| Tanque | 340 | 80 | 2 corazones | 250 |
| Demonio | 68 | 130 | 1 corazón, a distancia | 130 |
| Explosivo | 26 | 170 | Hasta 2 corazones, en 150 px | 100 |

**Salen del suelo** por trampillas a la vista, lejos de los jugadores y solo donde se pueda llegar a alguien. Tardan un momento en moverse. **Rodean las paredes** y no muerden dos a la vez al mismo jugador: estar rodeado es grave, pero deja medio segundo para salir. Estorban el paso.

**Cuántos**: `(4 + 2,5 × oleada) × (0,5 + 0,5 × jugadores)`, con 40 a la vez como mucho. De la 2 a la 7 son menos (7,5, 9, 10, 11, 13 y 17 para uno solo, en vez de 9 a 21,5), porque casi todas estrenan un tipo. Los números están en `scripts/Zombies/EnemyKind.cs` y `WavePlan.cs`.

**Cuándo**: a grupos, como en Left 4 Dead. Salen de 6 a 12 por una o dos trampillas, y otro grupo cada pocos segundos, hasta que alguien está apurado: pierde dos corazones, cae o mata a muchos muy de cerca. Entonces no sale nadie más hasta que se resuelve (12 segundos como mucho) y llegan **de 8 a 12 segundos de calma**. Si el equipo va sobrado no hay calma: viene el siguiente grupo. El total de la oleada no cambia. Lo decide `scripts/Zombies/WaveDirector.cs`, solo en el servidor.

**Niebla**: como en los demás modos, y se comparte lo que ven los compañeros. A los que vienen por detrás de una pared no se les ve, pero se les oye. El servidor no envía a los que nadie ve.

#### Curva de aparición

Casi todas las primeras oleadas traen algo nuevo, para que una partida corta ya lo enseñe. Desde la 8 están todos y la dificultad viene de la cantidad y las combinaciones.

| Oleada | Lo nuevo | Sensación |
|---------|-----------------|-----------|
| 1 | Zombie básico | Calentamiento. "Esto es fácil" |
| 2 | + Zombie rápido | Primeros sustos. "Ese casi me pilla" |
| 3 | Primer evento | Cambian las reglas |
| 4 | + Tanque | Necesitas coordinarte. "¡Disparadle todos al gordo!" |
| 5 | + Demonio, y primer tema | No puedes quedarte quieto |
| 7 | + Explosivo | Un error mata a medio equipo |
| 8+ | Todo mezclado, cada vez más | "¿Cómo hemos llegado hasta aquí?" |

---

## 7. Otros Modos

### 7.0 Objetivos por equipos

Los clásicos, con dos equipos que comparten lo que ven y ajustes en la sala. Las bajas no dan puntos al equipo.

| Modo | Reglas |
|---|---|
| **Capturar la bandera** | Llevar la bandera rival a la base propia, con la tuya en casa. Gana quien haga 3. Al caer se queda en el suelo; un compañero la devuelve tocándola, o vuelve sola a los 20 s. Se aparece en la mitad propia |
| **Dominio** | Tres zonas: una junto a cada base y otra en medio. Se toman en 4 s estando solo tu equipo dentro (la mitad si sois dos) y dan un punto por segundo. Gana quien llegue a 200 |
| **Baja confirmada** | Quien cae deja una placa 30 s. Si la coge un rival, punto; si la coge un compañero, se anula. Gana quien llegue a 20 |

**Qué se ve**: las banderas en el suelo, las zonas y las placas se ven siempre, a través de la niebla. Se sabe **quién** lleva una bandera, pero no **dónde** está: eso no se envía a quien no lo ve. Salvo que la lleve más de 30 s seguidos: entonces, cada 5 s, los rivales ven en qué casilla de 256 px anda. Esconderse con ella no puede salir gratis.

### 7.1 Duelo por equipos

Dos equipos iguales, de 2 a 4, con las reglas del Deathmatch. Gana el que llegue antes a 25 bajas o vaya por delante al acabar el tiempo. Entra en el sorteo cuando sois 4, 6 u 8.

- **Se comparte lo que se ve.** Los compañeros se ven siempre. Un rival que solo ve un compañero aparece también en tu pantalla, dentro de tu zona oscura: avisar de dónde están es útil sin tener que hablar.
- **Los compañeros se atraviesan**, para no taponar puertas.
- **Sin fuego amigo**, ni con balas ni con explosiones: jugando con desconocidos se usaría para molestar.
- El reparto separa primero a las personas y rellena con bots. Quien entra tarde va al equipo con menos gente.
- Los compañeros se distinguen por un aro y el nombre azul; los rivales, por el nombre rojo.

### 7.2 Modos híbridos

Ideas exploradas, no comprometidas para implementación cercana:

**Infección**: un jugador muerto se convierte en zombie controlable y caza a los supervivientes. La partida termina cuando todos están infectados o los supervivientes aguantan X oleadas.

**Traidor**: modo Endless pero un jugador es secretamente un traidor. Puede sabotear y, en un momento dado, atacar a los compañeros.

Estos modos requieren que la infraestructura de red soporte cambio de equipo en runtime y roles ocultos. Se contemplan en el diseño para que la arquitectura los permita.

---

## 8. Progresión y Recompensas

### 8.1 Dentro de la partida (Zombies)

El jugador empieza con la pistola y 3 HP. A lo largo de la partida progresa mediante la economía de puntos: compra armas mejores en wall buys o prueba suerte en la Mystery Box, desbloquea zonas del mapa abriendo puertas, y adquiere perks que mejoran sus capacidades. Se llevan dos armas, que se cambian con Q: comprar una tercera es dejar otra. Esta progresión económica crea una curva de poder que compensa la dificultad creciente de las oleadas.

Los eventos de oleada también funcionan como progresión: el jugador quiere llegar a oleadas altas porque sabe que ahí pasan cosas nuevas que no ha visto.

### 8.2 Entre partidas

La meta-progresión existe para dar razones de volver, no para dar ventaja.

**Logros con historia**: no "mata 1000 zombies", sino logros que son anécdotas. "Sobrevive a la Patata Caliente sin tocar a nadie", "Revive a un compañero teniendo 1 HP", "Completa una oleada en la oscuridad total sin que muera nadie". Los logros se convierten en historias que compartes. Hay 18 (`scripts/Progress/Achievement.cs`).

**Personalización cosmética**: skins de personaje, colores, efectos visuales de disparo, emotes. Se desbloquean por jugar, por logros, por llegar a oleadas altas. No afectan al gameplay. De momento: ocho rastros de bala que dan algunos logros, y el nombre de cada logro como título en el marcador. Los personajes son libres para todos.

El servidor decide quién consigue un logro y lo guarda en su cuenta. Jugando sin conexión o por conexión directa se guardan aparte, en el ordenador, y no cuentan para la cuenta.

**Medallas de buena jugada** ([#165](https://github.com/rubenhig/ZombieBox/issues/165)): avisos breves en el multijugador que premian pensar, no solo apuntar. No desbloquean nada y se ganan muchas veces. Cada una, con su condición y su frase, está en `scripts/Progress/Medal.cs`; `MedalJudge.cs` hace las cuentas en el servidor. Reglas:

- Una medalla solo puede decir algo de quien la gana, de quien ya ha caído o de lo que sale en el aviso de bajas. Nunca que alguien estaba mirando, escondido o dónde cayó un compañero. Por eso «Vigía», la de quien puso la cámara, llega solo cuando el rival ya ha caído.
- Con una bala cuenta lo que tenía delante quien disparó: lo que se haya movido mientras volaba, no.
- Quien se va deja de contar: no se salva ni se venga a quien ya no está.
- El aviso sale entre el reloj y el personaje, o debajo de él si está pegado arriba. De cada baja se enseñan dos como mucho, las que más dicen, y se descarta la que lleve 3 s esperando. En los resultados salen todas.
- Durante la partida solo la ve, y la oye, quien la gana. Las de todos salen al final. A quien ha caído, o a quien pasaba por allí, no le llega nada: tampoco de una silenciada.
- `tools/medals.sh` juega con bots y cuenta cuántas salen de cada una, para encontrar las que sobran y las que no salen nunca.

Aún no se guardan en la cuenta. Haría falta que `server_result` aceptara en cada jugador `medals: { "surprise": 2, … }`, por `Id`, nunca por posición, y que el backend las sumara a un contador por cuenta que solo escriba el servidor y que se lea con el perfil. `GameHost.Count` es donde se añadirían: se suman, porque alguien puede irse y volver, así que hay que contar también al que se va.

**Estadísticas sociales**: kills totales, oleada récord, tiempo jugado. Pero sobre todo: estadísticas compartidas con amigos. "Jaime te ha revivido 47 veces. Tú a él, 3." "Tu equipo con Pablo tiene una media de oleada 22." Los números cuentan la historia de tu grupo.

**Leaderboards**: rankings por oleada alcanzada, por kills, por equipo. La competencia entre grupos de amigos es la retención más fuerte en un juego social.

**Principio**: un jugador nuevo y uno veterano tienen las mismas herramientas dentro de la partida. La diferencia es skill y experiencia, no horas de grind.

---

## 9. Estilo Visual y Arte

### Estilo actual

Top-down 2D con sprites simples. Funcional para iterar sobre gameplay.

### Estilo aspiracional

Isométrica 2.5D (estilo Hades, Diablo). Da profundidad visual manteniendo la jugabilidad 2D. Es un cambio moderado si se mantiene en 2D (sprites isométricos, TileMap isométrico) o un cambio grande si se pasa a 3D real (modelos, CharacterBody3D).

**Decisión**: se completa el gameplay en top-down 2D. La migración visual se evalúa cuando las mecánicas estén sólidas.

### Dirección artística

| Aspecto | Dirección |
|---------|-----------|
| **Tono** | Semi-cartoon. Violencia estilizada, no realista |
| **Paleta** | Base oscura con acentos brillantes: armas naranjas, power-ups azules/verdes, daño rojo |
| **Legibilidad** | Prioridad máxima. Enemigos, aliados, items y proyectiles distinguibles al instante. Proyectiles enemigos visualmente distintos a los del jugador |
| **Feedback** | Partículas al impactar, screen shake en explosiones, flash de daño. El juego se siente potente |

### Referencias visuales

Boxhead (simplicidad, legibilidad), Call of Duty Zombies (estructura de mapa con puertas y máquinas), Hades (estilo isométrico aspiracional), Brotato (interfaz limpia con muchas cosas en pantalla), Vampire Survivors (satisfacción visual de destrucción masiva).

---

## 10. Áreas Pendientes de Diseño Detallado

Las siguientes áreas tienen su dirección definida pero requieren diseño específico en la revisión de diseño o al implementarlas.

### Sistema de Números / Balance

El modelo base del juego (HP del jugador, daño por enemigo, daño por arma, precios de wall buys/perks/puertas, puntos por kill, cantidad de enemigos por oleada) se definirá mediante iteración y playtesting. El punto de partida es: el jugador tiene 3 HP, los enemigos básicos hacen 1 de daño por contacto. El resto de números se derivan de ahí.

### UI / HUD

Qué información ve el jugador en pantalla: su HP, su arma actual, sus puntos, oleada actual. Pendiente de decidir: ¿se ve el HP de los compañeros? ¿Hay indicador de quién tiene qué arma? ¿Se ve el cronómetro de eventos como Patata Caliente en pantalla de todos o solo del afectado? La cantidad de información visible afecta directamente a las decisiones sociales.

### Dirección de Audio

El audio no es decorativo en un juego cooperativo social. Sonidos clave a diseñar: alarma de Patata Caliente, sonido de compañero cayendo herido, el silencio y ambiente de Luz vs Oscuridad, feedback de compra en wall buys y perk machines, sonidos distintos por tipo de enemigo. El audio refuerza la experiencia social y la urgencia.

### Level Design

El mapa sigue el modelo de zonas desbloqueables por puertas. Los principios de diseño son: la zona inicial debe ser pequeña (presión inmediata), los cuellos de botella deben existir para que Body Blocking funcione, las perk machines y la Mystery Box deben estar distribuidas en zonas que requieran abrir puertas, y debe haber zonas abiertas para maniobrar y zonas cerradas para crear tensión.

---

## 11. Alcance de Zombies completo

Contenido previsto para Zombies una vez validados el Deathmatch mínimo y una primera versión corta de Zombies. El recorte definitivo se decide en la revisión de diseño ([#7](https://github.com/rubenhig/ZombieBox/issues/7)).

### Incluye

- Modo Endless funcional (2-4 jugadores online)
- Movimiento, apuntado y disparo
- 4 armas: pistola, metralleta, escopeta, lanzacohetes
- Sistema de puntos individuales por kills
- Wall buys y Mystery Box para obtener armas
- Puertas comprables para desbloquear zonas del mapa
- Perk machines (catálogo inicial por definir)
- Body blocking entre jugadores
- Economía individual como recurso escaso
- Fuego amigo en armas de área
- Héroe Caído + Revive con sacrificio
- 4 eventos de oleada: Patata Caliente, Zona de Sacrificio, Imán de Zombies, Luz vs Oscuridad
- 5 tipos de enemigos con curva de aparición progresiva
- Pausa entre oleadas (reposicionamiento y compras)
- 1 mapa con zonas desbloqueables

### No incluye

- Modos híbridos
- Meta-progresión (logros, cosméticos, leaderboards)
- Matchmaking automático (de momento, salas)
- Mecánicas activas entre oleadas
- Vista isométrica
- Audio/música definitivos (placeholders aceptables)
- Más de un mapa

### Lista de assets estimada

| Tipo | Cantidad | Notas |
|------|----------|-------|
| Sprites jugador | 1 (con variantes de color para cada peer) | Top-down, rotación libre |
| Sprites enemigos | 5 (uno por tipo) | Distinguibles por silueta y color |
| Sprites armas | 4 | Icono en wall buy + proyectil |
| Sprites interactuables | Wall buys, Mystery Box, perk machines, puertas | Legibles y distinguibles |
| Tilemap | 1 mapa (zonas desbloqueables con puertas) | Zona inicial + zonas expandibles |
| Efectos | Impacto, explosión, flash daño, partículas muerte | Pueden ser simples |
| UI | HUD (vida, arma, puntos, oleada), pantalla game over | Funcional, no final |

---

## 12. Plan de Producción

Los hitos y su orden están en [roadmap.md](./roadmap.md). Las tareas, en las [issues](https://github.com/rubenhig/ZombieBox/issues).

---

## Banco de Ideas

Las ideas sin comprometer están en [ideas.md](./ideas.md).
