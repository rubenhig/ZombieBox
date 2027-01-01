# ZombieBox - Banco de ideas

Ideas recogidas para decidir el diseño. **Nada de aquí está comprometido**: lo aprobado pasa al [GDD](./game-design.md). La propuesta vigente es la de la sección 0; el resto es la lluvia de ideas del 29-12-2026.

**Regla para todas**: se aprende en un minuto. La profundidad sale de cuándo y dónde se usan las cosas, no de lo difícil que sea hacerlas.

## 0. Propuesta de enero de 2027

Los objetos actuales (barricada, señuelo, bidón y alarma) no gustan. Esta es la propuesta para sustituirlos, **pendiente de elegir** ([#137](https://github.com/rubenhig/ZombieBox/issues/137)). Fuentes en [research-2027.md](./research-2027.md).

**Cómo se usan todos**: mantener la tecla enseña el alcance y soltar lanza hacia el cursor. Dos huecos, con una carga que vuelve a los 25-40 s; en Último en pie, un uso por ronda.

| Aparato | Qué hace | Cómo se responde | Opinión |
|---|---|---|---|
| **Humo** | Tapa la vista, no las balas. 130 px durante 8 s | Disparar a ciegas, rodear, esperar a la salida | Primera tanda |
| **Cegadora** | Un segundo viendo solo lo que tienes al lado. Puedes moverte y disparar | Darse la vuelta o cubrirse | Primera tanda, en lugar de aturdir |
| **Cámara** | El *ward*: ves lo que ve ella. Una por jugador | Pita de cerca y se rompe de un disparo | Primera tanda |
| **Sonda** | Tres pulsos que marcan a quien se mueve, no a quien camina | Pararse o salir del círculo | Segunda tanda |
| **Conmoción** | 1,2 s más lento y con peor puntería | Salir del círculo antes de que estalle | Segunda tanda |
| **Charco pegajoso** | Zona lenta donde siempre se oyen los pasos | Rodearla | Segunda tanda |
| **Impulso** (Espacio) | Salto corto, cada 7 s | Provocarlo y atacar después | Probar aparte: contradice el «no hay dash» del GDD y una bala puede darte después de apartarte |

**Aturdir del todo, no**: aquí se mata en 0,5-1,1 s, así que un segundo sin poder moverse es una muerte. Tampoco gancho, definitivas ni ver a través de paredes.

**Controles**: WASD. El ratón ya dirige el arma y el cono de visión; con clic para moverse, huir obliga a dejar de mirar a quien te persigue. LoL añadió WASD en 2025 porque es lo más familiar para quien empieza. Se prueba de todos modos ([#140](https://github.com/rubenhig/ZombieBox/issues/140)).

**El gancho**: en Último en pie, quien pierde la ronda elige una mejora entre tres, cada una con su pega. Sobre esto se contradicen dos ideas nuestras: antes se propuso descartar el objeto extra para quien va perdiendo. Por eso sería opcional en la sala.

**Identidad**: equipo común para todos y aspecto propio, no personajes con habilidades. Un plantel pide arte, equilibrio y contenido nuevo sin parar; si se quieren más adelante, pueden ser combinaciones ya hechas de estos aparatos.

**Zombies**: adelantar los enemigos interesantes, oleadas con picos y calma, un enemigo que atrapa y solo suelta un compañero, elegir una mejora entre tres y una salida a mitad de partida.

**Mapas**: hierba que esconde, suelos que suenan y trampas con interruptor, de una en una. El bidón queda mejor como parte del mapa.

**Para volver**: equipos listos para quien empieza, historia con cada amigo, medallas de buena jugada y maestría sin ventajas. El pase de temporada espera a que haya gente jugando a menudo: obliga a producir contenido siempre.

**Para quién**: los PvP desde arriba han cerrado por no retener a desconocidos (SUPERVIVE, PUBG: Blindspot). Aguantan mejor los pequeños que se juegan con amigos. Se diseña para 2-8 amigos con bots, sin depender de colas llenas.

## 1. Base común

Piezas que sirven para los dos modos.

| Idea | Prioridad |
|---|---|
| **Barricada**: tapa la vista y las balas, y se rompe a tiros. Una tecla enseña la silueta delante de ti, clic y se monta; se alinea sola | Núcleo |
| **Señuelo**: imita pasos o disparos en otro sitio | Núcleo |
| **Zombis atraídos por el ruido** | Solo en el modo Zombies |
| **Caminar en silencio**: más lento, pero no se te oye | Segunda tanda |
| **Alarma**: suena si alguien pasa cerca | Hecha |
| **Bidón explosivo**: cobertura hasta que alguien le dispara | Hecho |
| **Puertas** que se abren, se atrancan y chirrían | Más adelante |
| **Paredes finas** que se pueden reventar | Más adelante |
| Humo, maniquí que parece un jugador, apagar las luces de una zona | Sin priorizar |
| La caja cambia: se mueven paredes entre rondas | Sin priorizar |

Si hay varios objetos: barra de 3 huecos (teclas 1, 2 y 3) y el mismo gesto para todos.

## 2. Multijugador

| Idea | Prioridad |
|---|---|
| **La caja se encoge** al final de la ronda, para que nadie se esconda siempre | Núcleo |
| **Jaulas** que cualquiera puede abrir para soltar zombis | Segunda tanda |
| **Repetición de la muerte** desde arriba y sin niebla | Hecha, en Último en pie: a quien reaparece le diría dónde buscar a su rival |
| **Carta por ronda**: «a oscuras», «solo pistola» | Hecha en Último en pie. Para Zombies, pendiente |
| **Traidor** e **Infección** ([GDD 7.2](./game-design.md)) | Más adelante |
| Rondas a una vida, zona central que controlar, botín en el centro, cebo para la horda, zombi dormido, fantasma que hace un ruido, el que pierde la ronda elige el cambio del mapa | Sin priorizar |

Propuesta de descartar: trampilla que solo cruza su dueño (frustra) y objeto extra para quien va perdiendo (puede parecer injusto).

**Decidido**: el multijugador no lleva zombis y la ronda la gana el último en pie ([GDD, sección 5](./game-design.md)). Las jaulas y el cebo quedan para un posible modo mixto.

## 3. Zombies

Las reglas del modo están en el [GDD, sección 6](./game-design.md). La primera versión propuesta está en [#7](https://github.com/rubenhig/ZombieBox/issues/7).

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

## 4. Lo que hemos visto en otros juegos

| Juego | Lección |
|---|---|
| [PUBG: Blindspot](https://game8.co/articles/latest/pubg-blindspot-shuts-down-2-months-after-early-access-release) | 5v5 táctico desde arriba, bien valorado; según esta única fuente, cerraba a los dos meses por falta de jugadores |
| [ONSIGHT](https://store.steampowered.com/app/5044050/) | Lo más parecido (17-12-2026): visión limitada y sonido direccional. No menciona construir |
| [Battlerite](https://www.tentonhammer.com/articles/battlerite-what-went-wrong) | Un crítico lo achaca en parte a dividir a los jugadores entre modos |
| [Hunt: Showdown](https://pcgamer.com/noise-might-be-your-greatest-foe-in-hunt-showdown) | El ruido delata ante jugadores y monstruos |
| [Rainbow Six Siege](https://www.ubisoft.com/en-ca/game/rainbow-six/siege/news-updates/2RyPUypY9DdzDH2433hqTs/behind-the-wall-series-tools-of-defense) | Refuerzos contados; una pared permanente crea cuellos de botella |
| [Fortnite](https://www.gamesradar.com/fortnite-remove-building) | Construir era una barrera para muchos |

**Conclusión**: un juego táctico para grupos de amigos, que divierta ya con dos.
