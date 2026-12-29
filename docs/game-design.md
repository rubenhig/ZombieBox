# ZombieBox - Game Design Document

> **Versión**: 3.0
> **Última actualización**: Febrero 2026
> **Estado**: Documento vivo

---

## 1. Resumen y Visión

### Elevator Pitch

**ZombieBox** es un shooter arcade multijugador online (2-4 jugadores) donde lo importante no es matar zombies, sino lo que pasa entre los jugadores mientras lo hacen. Economía individual, fuego amigo, eventos impredecibles y mecánicas sociales convierten cada partida en una historia que contar después.

### ¿Qué lo hace único?

En la mayoría de shooters cooperativos, los jugadores están siempre del mismo lado. En ZombieBox, las mecánicas crean conflicto social de forma natural: los puntos son individuales y cada compra es una renuncia, el lanzacohetes puede matar a tu compañero, y en la oleada 12 te puede caer una infección que te obliga a perseguir a tus amigos. Los zombies son la excusa; las relaciones entre jugadores son el juego.

### Inspiración

El juego nace de dos fuentes principales. De **Boxhead**: oleadas de zombies, armas, vista top-down, simplicidad — el loop core y la accesibilidad. Del **modo Zombies de Call of Duty** (Kino der Toten): economía de puntos por kills, armas en wall buys, mystery box, perks en máquinas, mapa que se desbloquea con puertas comprables — la estructura económica y de progresión dentro de la partida. Lo que ZombieBox añade sobre ambos es un multijugador online con mecánicas diseñadas para generar momentos sociales memorables, inspiradas en la dinámica de juegos como Left 4 Dead (tensión cooperativa), Among Us (traición y risas) y Fall Guys (caos compartido).

### Público objetivo

Grupos de amigos que buscan sesiones rápidas (15-30 minutos) con mecánicas fáciles de entender pero partidas impredecibles. No requiere compromiso de tiempo largo ni curva de aprendizaje pronunciada. La diversión viene de jugar con otros, no de dominar sistemas complejos.

### Plataforma

PC (Windows/Linux). Input: teclado + ratón.

---

## 2. Ambientación

### Premisa

ZombieBox es, literalmente, una caja. Un espacio de contención donde criaturas — resultado de experimentos fallidos — son liberadas en oleadas. Los jugadores están ahí dentro. Nadie sabe exactamente por qué. Nadie pregunta demasiado.

Esta premisa sirve a dos propósitos: justifica la variedad de enemigos (son experimentos, cada uno puede ser distinto) y da libertad total de diseño (si algo no tiene sentido, la caja lo permite). El tono es desenfadado, sin pretensiones narrativas. El contexto existe para dar color, no para ser el foco.

### Tono

Semi-cartoon con humor negro ligero. Violencia estilizada (no gore realista). El juego no se toma en serio y no espera que el jugador lo haga. Los eventos absurdos (perseguir a tu amigo con una infección, empujarlo hacia los zombies "sin querer") encajan con el tono.

---

## 3. Mecánicas de Juego

### 3.1 Core Loop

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

### 3.2 Mecánicas Base

**Movimiento**: 8 direcciones con WASD. Rápido, sin inercia, sin delays. El movimiento es la evasión (no hay dash ni roll).

**Apuntado**: libre con ratón. El personaje rota hacia el cursor. Precisión directa, sin auto-aim.

**Disparo**: click izquierdo. Proyectiles físicos con trayectoria (no hitscan). Cooldown varía por arma.

**Cambio de arma**: Q. Las armas se ciclan entre las que tengas. Empiezas con la pistola, recoges el resto.

### 3.3 Economía de Puntos

Matar zombies da puntos. Los puntos son individuales — cada jugador tiene los suyos. Los puntos son la moneda para todo: comprar armas, abrir puertas, comprar perks. No se comparten automáticamente.

Esto es el motor de tensión social del juego. Cada punto que gastas es un punto que no tienes para otra cosa. ¿Compras la metralleta para ti o abres la puerta para que el equipo avance? El juego no te dice qué hacer — te obliga a elegir.

> *Pendiente de definir en implementación: puntos por tipo de enemigo, precios de armas/puertas/perks, curva económica por oleada.*

### 3.4 Armas

Cada arma cambia cómo disparas sin cambiar cómo te mueves ni apuntas.

| Arma | Disparo | Particularidad |
|------|---------|----------------|
| **Pistola** | Semi-automático, un proyectil | Arma base. Fiable, munición infinita |
| **Metralleta** | Automático, ráfaga rápida | Mucho volumen de fuego, menos daño por bala |
| **Escopeta** | Semi-automático, cono de proyectiles | Devastadora de cerca, inútil de lejos |
| **Lanzacohetes** | Semi-automático, proyectil con explosión de área | Daño masivo pero **puede matar a compañeros** (fuego amigo) |

Las armas se obtienen de dos formas:

**Wall Buys**: ubicaciones fijas en las paredes del mapa. Cada una vende un arma concreta a un precio conocido. Siempre están ahí, siempre cuestan lo mismo. Son la opción segura y predecible.

**Mystery Box**: una caja que aparece en una ubicación del mapa. Pagas un precio fijo y te da un arma aleatoria — puede ser mejor o peor que lo que tienes. Es más cara que una wall buy, pero es la única forma de conseguir ciertas armas. La Mystery Box puede cambiar de ubicación tras cierto uso.

Cualquier jugador puede comprar la misma arma de una wall buy — no es exclusiva. El conflicto social no viene de "te la quito" sino de "¿gasto mis puntos en esto o en otra cosa?".

### 3.5 Perks

Máquinas repartidas por el mapa que venden mejoras permanentes (duran toda la partida, se pierden al morir). Cada perk tiene una ubicación fija, lo que obliga a moverse a zonas concretas del mapa para comprarlo — exponiéndote.

**Principio de diseño**: los perks mejoran tu capacidad individual pero comprarlos requiere puntos que podrían usarse en beneficio del equipo (abrir puertas). Un jugador con todos los perks pero que no ha abierto ninguna puerta ha elegido su supervivencia sobre la del grupo.

> *Pendiente de definir en implementación: catálogo de perks concretos (tipo Juggernog/Speed Cola), precios, ubicaciones, límite de perks activos simultáneos.*

### 3.6 Puertas y Progresión del Mapa

El mapa empieza parcialmente cerrado. Los jugadores comienzan en una zona inicial pequeña. Las puertas bloquean el acceso a nuevas zonas que contienen wall buys, perk machines, la Mystery Box y más espacio para maniobrar.

Abrir una puerta cuesta puntos del jugador que la compra, pero el beneficio es para todos. Esta es la decisión social más recurrente del juego: cada puerta es una negociación implícita. "¿La abres tú o la abro yo?" "Yo ya abrí la última." "Pues yo me voy a comprar Juggernog."

> *Pendiente de definir en implementación: layout del mapa, número de puertas, precios por puerta, qué contiene cada zona.*

### 3.7 Mecánicas Sociales Permanentes

Estas mecánicas están siempre activas. Son las que definen la identidad del juego desde el primer minuto.

**Body Blocking**: los jugadores colisionan entre sí. No puedes atravesar a un compañero. En un pasillo estrecho, eres su escudo... o el que le bloquea la salida. Con el mapa progresivo de puertas, los cuellos de botella son frecuentes. Los momentos de "¡Quita de en medio que no paso!" son constantes.

**Economía Individual como Recurso Escaso**: los puntos son individuales. No se comparten. Todo cuesta puntos: armas, perks, puertas. Cada compra personal es una renuncia a contribuir al equipo. El recurso escaso no son los objetos — son tus puntos y cómo decides gastarlos. El jugador que se compra todo para sí mismo sobrevive mejor... hasta que necesita que alguien le abra una puerta o le reviva.

**Fuego Amigo (armas de área)**: las explosiones del lanzacohetes y el área de ciertos power-ups dañan a tus compañeros. No es un toggle: es una propiedad de ciertas armas. Coger el lanzacohetes es una responsabilidad. "Te juro que estaba apuntando al zombie."

**Héroe Caído + Revive con Sacrificio**: cuando un jugador llega a 0 HP, no muere inmediatamente. Cae al suelo en estado herido. Los compañeros pueden acercarse y revivirlo, pero revivir cuesta: le das un corazón de tu propia vida. Si tienes 3 HP, tu amigo revive con 1 y tú te quedas con 2. Si solo te queda 1 de vida, revivirlo te mata a ti. Esto genera los momentos más intensos del juego: el heroísmo real de sacrificarte, o la traición de dejarlo morir porque "no me podía arriesgar".

### 3.8 Eventos de Oleada

Además de traer más y mejores enemigos, ciertas oleadas traen un evento que cambia la dinámica social de golpe. Los eventos son aleatorios o están asignados a oleadas concretas. Hacen que cada partida sea distinta.

#### Patata Caliente

Un enemigo especial golpea a un jugador y lo "infecta". Aparece un cronómetro de 10 segundos. El infectado puede tocar a un compañero para pasarle la infección (el cronómetro se reinicia para el nuevo infectado). La infección se puede pasar un máximo de 3 veces. El último que la tiene cuando se acaban los pases, explota (daño masivo a sí mismo y alrededor).

El momento: tu mejor amigo te persigue desesperado mientras tú gritas "¡Aléjate de mí!". Los otros dos intentan alejarse de ambos.

#### Zona de Sacrificio

Un círculo aparece en el suelo. Si un jugador permanece dentro, se carga una barra que al completarse otorga un super arma o limpia la oleada. Mientras estás dentro, los zombies se concentran en tu posición. Alguien tiene que quedarse dentro y alguien tiene que cubrirle.

El momento: "¡Quédate tú dentro que yo te cubro!" Y de repente vienen demasiados y el que cubría se va corriendo, dejando al otro solo en el círculo.

#### Imán de Zombies

Un objeto aparece en el mapa. Al recogerlo, el 100% de los zombies del mapa ignoran a los demás y te persiguen exclusivamente a ti durante 15 segundos.

El momento: el jugador heroico que dice "¡Corred a por la munición, yo me los llevo!" O el troll que lo recoge y corre directamente hacia donde están sus amigos escondidos.

#### Luz vs Oscuridad

El mapa se queda a oscuras. Solo se ve un pequeño radio alrededor de cada jugador. Aparece un orbe de luz que un jugador puede recoger: ilumina un área grande a su alrededor, pero mientras lo lleva no puede disparar. El equipo tiene que proteger al portador.

El momento: el portador se asusta, sale corriendo, y deja a los demás a ciegas gritando "¡Jaime, vuelve con la luz que no veo nada!".

### 3.9 Entre Oleadas

Pausa de 3-5 segundos. Los jugadores pueden reposicionarse, comprar en wall buys y perk machines, y prepararse para la siguiente oleada. No hay mecánica activa entre oleadas en el MVP. En el futuro se contempla añadir votación de suministros o elección de mejoras.

### 3.10 Controles

| Input | Acción |
|-------|--------|
| WASD | Moverse (8 direcciones) |
| Ratón | Apuntar (rotación del personaje) |
| Click izquierdo | Disparar (mantener para automáticas) |
| Q | Cambiar arma |
| E (cerca de aliado herido) | Revivir compañero |
| F / Click en objeto | Interactuar (comprar arma, abrir puerta, comprar perk) |

---

## 4. Enemigos

Los enemigos son experimentos fallidos liberados en la caja. Cada tipo tiene un comportamiento distinto. La dificultad escala por combinación de tipos, no por inflar stats. Cada enemigo da puntos al morir.

### Catálogo

| Enemigo | Cómo se comporta | Cuánto aguanta | Lo peligroso que es |
|---------|-------------------|----------------|---------------------|
| **Zombie básico** | Camina hacia el jugador más cercano. Lento y predecible | 1 golpe lo mata | Daño por contacto. Peligroso en masa |
| **Zombie rápido** | Igual que el básico pero mucho más rápido | 1 golpe | Difícil de apuntar. Te flanquea |
| **Tanque** | Camina lento pero no para. Absorbe mucho daño | 5+ golpes | Daño alto por contacto. Bloquea pasillos |
| **Demonio** | Mantiene distancia y dispara proyectiles | 2 golpes | Te obliga a moverte, no puedes campear |
| **Explosivo** | Carga directo hacia ti y explota al llegar | 1 golpe | Daño masivo de área. Si lo matas cerca, también explota |

> *Pendiente de definir en implementación: puntos que otorga cada tipo de enemigo, cantidad de enemigos por oleada, fórmula de escalado.*

### Curva de aparición

Las oleadas tempranas solo tienen zombies básicos. Cada cierto número de oleadas, un tipo nuevo entra en la rotación. A partir de la oleada 30+, todos los tipos aparecen mezclados y la dificultad viene del volumen y las combinaciones.

| Oleadas | Enemigos activos | Sensación |
|---------|-----------------|-----------|
| 1-5 | Solo zombie básico | Calentamiento. "Esto es fácil" |
| 6-10 | + Zombie rápido | Primeros sustos. "Ese casi me pilla" |
| 11-15 | + Tanque | Necesitas coordinarte. "¡Disparadle todos al gordo!" |
| 16-20 | + Demonio | No puedes quedarte quieto. Presión constante |
| 21+ | + Explosivo | Caos total. Un error mata a medio equipo |
| 30+ | Todo mezclado, cantidades crecientes | "¿Cómo hemos llegado hasta aquí?" |

---

## 5. Modos de Juego

Todos los modos comparten las mecánicas de la sección 3 (movimiento, disparo, armas, daño). Cada modo define sus propias reglas de sesión.

### 5.1 Endless (PvE Cooperativo) — PRIORIDAD 1

El modo principal. 2-4 jugadores cooperan para sobrevivir oleadas infinitas. No hay victoria: el objetivo es llegar lo más lejos posible.

| | |
|---|---|
| **Jugadores** | 2-4 (cooperativo) |
| **Duración** | Hasta que todos mueran |
| **Oleadas** | Infinitas, dificultad progresiva |
| **Objetivo** | Sobrevivir el mayor número de oleadas |
| **Derrota** | Todos los jugadores muertos (heridos sin revivir cuentan) |
| **Eventos** | Se activan aleatoriamente o en oleadas predefinidas |
| **Economía** | Puntos individuales por kills, wall buys, mystery box, perks, puertas |

### 5.2 Deathmatch (PvP) — PRIORIDAD 2

Todos contra todos. Mismas mecánicas de combate, sin enemigos IA.

| | |
|---|---|
| **Jugadores** | 2-4 (competitivo) |
| **Duración** | Por tiempo (5 min) o por kills |
| **Respawn** | Sí (con invulnerabilidad breve) |
| **Armas** | Solo por pick-up en mapa |
| **Victoria** | Más kills al terminar |

### 5.3 Team Deathmatch — PRIORIDAD 3

Variante de Deathmatch en equipos (2v2). Mismas mecánicas, puntuación por equipo.

### 5.4 Modos Híbridos — FUTURO

Ideas exploradas, no comprometidas para implementación cercana:

**Infección**: un jugador muerto se convierte en zombie controlable y caza a los supervivientes. La partida termina cuando todos están infectados o los supervivientes aguantan X oleadas.

**Traidor**: modo Endless pero un jugador es secretamente un traidor. Puede sabotear y, en un momento dado, atacar a los compañeros.

Estos modos requieren que la infraestructura de red soporte cambio de equipo en runtime y roles ocultos. Se contemplan en el diseño para que la arquitectura los permita.

---

## 6. Progresión y Recompensas

### 6.1 Dentro de la partida

El jugador empieza con la pistola y 3 HP. A lo largo de la partida progresa mediante la economía de puntos: compra armas mejores en wall buys o prueba suerte en la Mystery Box, desbloquea zonas del mapa abriendo puertas, y adquiere perks que mejoran sus capacidades. Las armas compradas no se pierden: se acumulan y se ciclan con Q. Esta progresión económica crea una curva de poder que compensa la dificultad creciente de las oleadas.

Los eventos de oleada también funcionan como progresión: el jugador quiere llegar a oleadas altas porque sabe que ahí pasan cosas nuevas que no ha visto.

### 6.2 Entre partidas

La meta-progresión existe para dar razones de volver, no para dar ventaja.

**Logros con historia**: no "mata 1000 zombies", sino logros que son anécdotas. "Sobrevive a la Patata Caliente sin tocar a nadie", "Revive a un compañero teniendo 1 HP", "Completa una oleada en la oscuridad total sin que muera nadie". Los logros se convierten en historias que compartes.

**Personalización cosmética**: skins de personaje, colores, efectos visuales de disparo, emotes. Se desbloquean por jugar, por logros, por llegar a oleadas altas. No afectan al gameplay.

**Estadísticas sociales**: kills totales, oleada récord, tiempo jugado. Pero sobre todo: estadísticas compartidas con amigos. "Jaime te ha revivido 47 veces. Tú a él, 3." "Tu equipo con Pablo tiene una media de oleada 22." Los números cuentan la historia de tu grupo.

**Leaderboards**: rankings por oleada alcanzada, por kills, por equipo. La competencia entre grupos de amigos es la retención más fuerte en un juego social.

**Principio**: un jugador nuevo y uno veterano tienen las mismas herramientas dentro de la partida. La diferencia es skill y experiencia, no horas de grind.

---

## 7. Estilo Visual y Arte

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

## 8. Áreas Pendientes de Diseño Detallado

Las siguientes áreas tienen su dirección definida pero requieren diseño específico durante la implementación de la Fase 3.

### Sistema de Números / Balance

El modelo base del juego (HP del jugador, daño por enemigo, daño por arma, precios de wall buys/perks/puertas, puntos por kill, cantidad de enemigos por oleada) se definirá mediante iteración y playtesting. El punto de partida es: el jugador tiene 3 HP, los enemigos básicos hacen 1 de daño por contacto. El resto de números se derivan de ahí.

### UI / HUD

Qué información ve el jugador en pantalla: su HP, su arma actual, sus puntos, oleada actual. Pendiente de decidir: ¿se ve el HP de los compañeros? ¿Hay indicador de quién tiene qué arma? ¿Se ve el cronómetro de eventos como Patata Caliente en pantalla de todos o solo del afectado? La cantidad de información visible afecta directamente a las decisiones sociales.

### Dirección de Audio

El audio no es decorativo en un juego cooperativo social. Sonidos clave a diseñar: alarma de Patata Caliente, sonido de compañero cayendo herido, el silencio y ambiente de Luz vs Oscuridad, feedback de compra en wall buys y perk machines, sonidos distintos por tipo de enemigo. El audio refuerza la experiencia social y la urgencia.

### Level Design

El mapa sigue el modelo de zonas desbloqueables por puertas. Los principios de diseño son: la zona inicial debe ser pequeña (presión inmediata), los cuellos de botella deben existir para que Body Blocking funcione, las perk machines y la Mystery Box deben estar distribuidas en zonas que requieran abrir puertas, y debe haber zonas abiertas para maniobrar y zonas cerradas para crear tensión.

---

## 9. Contenido y Alcance (MVP)

Lo mínimo para que el juego sea jugable y divertido. Todo lo demás es posterior.

### MVP incluye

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

### MVP NO incluye

- Modos PvP (Deathmatch, Team DM, Híbridos)
- Meta-progresión (logros, cosméticos, leaderboards)
- Matchmaking automático (conexión por IP en MVP)
- Mecánicas activas entre oleadas
- Vista isométrica
- Audio/música definitivos (placeholders aceptables)
- Más de un mapa

### Lista de assets estimada (MVP)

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

## 10. Plan de Producción

### Hitos

```
[Fase 1] Prototipo base                    ✅ Hecho
         Servidor dedicado + clientes conectados
         Movimiento, disparo, oleadas básicas

[Fase 2] Netcode avanzado                  🔄 En progreso
         Client-side prediction
         Entity interpolation
         Lag compensation

[Fase 3] MVP jugable
         Sistema de puntos y economía
         Wall buys, Mystery Box, Perk machines
         Mapa con puertas desbloqueables
         Mecánicas sociales (body blocking, fuego amigo)
         Héroe Caído + Revive
         5 tipos de enemigos
         4 armas completas
         Eventos de oleada (4 eventos)
         Curva de dificultad por oleadas

[Fase 4] Backend e infraestructura
         Autenticación, matchmaking (Nakama)
         Orquestación de servidores
         Leaderboards y estadísticas

[Fase 5] Modos adicionales
         Deathmatch, Team Deathmatch
         Modos híbridos (Infección, Traidor)

[Fase 6] Profundidad y polish
         Meta-progresión (logros, cosméticos)
         Más mapas
         Evaluación de migración visual (isométrica)
         Audio y música definitivos
         Balanceo
```

---

## Banco de Ideas (No priorizadas)

Ideas exploradas durante el diseño que no entran en el MVP pero se guardan para futuras fases.

### Eventos de oleada adicionales

- **Vínculo de Sangre**: une la vida de dos jugadores durante 30s. Si uno recibe daño, el otro también
- **Cámara del Pánico**: habitación con suministros, la puerta se cierra, solo caben 1-2
- **Puertas Trampa**: puertas que se cierran temporalmente al cruzarlas
- **Bounty Inverso**: un jugador coronado da buff a todos pero todos los zombies le persiguen
- **Pacto del Diablo**: altar que da arma OP a uno pero quita vida a otro
- **Estampida Dirigida**: lanza a todos los zombies en una dirección
- **Enemigo Espejo**: enemigo que copia tus movimientos en espejo
- **Terreno Reactivo**: partes del mapa se destruyen con explosiones

### Mecánicas permanentes adicionales

- **Cadena de Recarga**: recargas más rápido cerca de un aliado
- **Magnetismo de Loot**: power-ups caminan hacia el jugador más cercano
- **Arma de Hielo**: congela enemigos y compañeros
- **Propulsor**: empuja a todo (zombies y amigos)
- **Vínculo de Energía**: dos jugadores unidos por un rayo que mata zombies al contacto
- **Torreta Humana**: un jugador se sube a hombros de otro, el de arriba dispara, el de abajo mueve

### Mecánicas entre oleadas

- **Votación de Suministros**: cae una mejora, se vota quién se la queda
- **Tienda de un Solo Cliente**: tienda con puntos de equipo compartidos
- **Elecciones roguelite**: elegir entre 2-3 mejoras al terminar oleada

### Ideas de muerte alternativas

- **Cámara de Muerte**: al morir, controlas un fantasma que marca enemigos para los vivos (o los trollea)
- **Respawn por oleada**: mueres pero vuelves en la siguiente oleada

### Otros

- **Combo Multiplicador Compartido**: hay que turnarse los kills para mantener el combo
- **Granadas de Efecto Amigo**: ciegan a todos en el área
- **Radio de Comunicación**: solo oyes el voice chat de compañeros cercanos en el mapa
- **El Tótem**: objeto que regenera vida a todos si lo defiendes
- **Pack-a-Punch**: máquina para mejorar armas existentes (mayor daño, efectos especiales) a cambio de un coste alto de puntos
- **Barreras/Ventanas reparables**: puntos de spawn de zombies que los jugadores pueden reparar temporalmente por puntos extra
