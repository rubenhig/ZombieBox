# ZombieBox - Banco de ideas

Ideas recogidas para decidir el diseño. **Nada de aquí está comprometido**: lo aprobado pasa al [GDD](./game-design.md). La prioridad es la de la lluvia de ideas del 29-12-2026.

**Regla para todas**: se aprende en un minuto. La profundidad sale de cuándo y dónde se usan las cosas, no de lo difícil que sea hacerlas.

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
