# Cómo encaja todo: diseño v5

**Borrador para aprobar**, ya revisado por cuatro críticos (reglas, red y trampas, quien juega por primera vez, y orden del trabajo). Al aprobarse pasa al [GDD](./game-design.md) y a [decisiones](./decisions.md), y este documento se borra. Los números son de partida.

## 1. El juego en una frase

> Un shooter desde arriba para noches con amigos, donde **gana quien sabe dónde está el otro**.

Filtro para todo lo nuevo: entra si crea información, la quita o la convierte en ventaja. Lo que solo añade daño, no.

**Una palabra por cosa.** *Equipo*: tu bando. *Armas* y *aparatos*: lo que llevas. *Conjunto*: una combinación ya hecha. *Ventaja*: lo que se compra en Zombies. *Pacto*: elegir una entre tres, con su pega.

## 2. Lo que llevas

Un arma principal a elegir, la pistola y dos aparatos, los mismos para todos desde la primera partida, en todos los modos. En Zombies las armas se compran.

| Modo | Cuándo vuelve un aparato |
|---|---|
| Con reaparición: duelos y objetivos | 30 s después de que acabe su efecto |
| Último en pie | En la siguiente ronda |
| Zombies | En la siguiente oleada |

- **Morir no lo rellena.** La espera es del hueco: cambiar de aparato no la salta, y salir y volver tampoco.
- Bajo cada icono se lee cuándo vuelve: «18 s», «próxima ronda», «próxima oleada».
- Lo que le queda a un rival no se envía a nadie.

## 3. Los tres primeros aparatos

**Gesto**: un toque lanza al cursor. Si se mantiene la tecla, se ve antes el alcance y dónde cae, y sale al soltarla. Clic derecho cancela. Todo lo que se lanza pasa por encima de las paredes. Todos tardan al menos 0,4 s en actuar y se ven u oyen venir.

| | **Humo** | **Cegadora** | **Cámara** |
|---|---|---|---|
| **Qué hace** | Corta la vista, no las balas | Solo ves lo que tienes al lado | Ves lo que ve ella, y tu equipo también |
| **Tamaño** | 130 px, 8 s | Afecta a 350 px, 1,2 s | 320 px alrededor, 40 s |
| **Regla exacta** | Si la línea entre dos personas toca humo, solo se ven a menos de 80 px, **los dos por igual** | Te quedas con los 170 px que se notan siempre. No cuenta lo que ven tus compañeros ni tus cámaras | Una por jugador. Pita a menos de 220 px y se rompe de un disparo |
| **Cómo se responde** | Disparar a ciegas, rodear, esperar | Darle la espalda cuando estalla, o cubrirse | Romperla (te delata) o cegarla |

**Entre ellos**: el humo tapa la cámara; la cegadora apaga la cámara 5 s sin delatarte; la cegadora, si cae dentro del humo, lo deshace y no ciega. Así el humo también tiene quien le gane.

**Detalles que deciden partidas**
- La cegadora no baja de 170 px porque la escopeta mata de un disparo a 150 o menos: sería aturdir con otro nombre.
- Ciega a quien la tenga en la mitad de delante. Se ve en los 360 grados, pero girarse a tiempo debe servir de algo.
- Cuenta haberla tenido delante en los últimos 0,2 s, no solo en el instante del estallido. Si no, un programa se giraría justo entonces y sería inmune.
- No ciega a los compañeros. A quien la lanza, sí.
- Si aciertas a alguien que no ves, sabes que has dado, pero no dónde. Con la cegadora, a cuántos, nunca a quién.
- Una bala, una baja, una explosión y una cegadora se ven y suenan distintas al dar.
- Lanzar un aparato quita la protección de recién aparecido.
- Si tu cámara ve a alguien fuera de tu pantalla: sonido, flecha en el borde y una ventana pequeña mientras dure.

## 4. En cada modo

| Modo | Qué cambia |
|---|---|
| **Último en pie** | Preparación fija de 5 s, también con la carta «Con prisa», y en ella solo se puede poner la cámara. Al caer, tu cámara se apaga |
| **Capturar la bandera** | Quien la lleva más de 30 s seguidos se ve en el mapa de forma aproximada cada 5 s. Ya hoy conviene esconderse con ella; con cámaras sería peor |
| **Dominio** | A 200 puntos en vez de 100: ahora puede acabar en menos de un minuto |
| **Duelo, por equipos y Baja confirmada** | Solo la regla común |
| **Zombies** | En un paso propio (sección 9) |

**En Zombies, las mismas reglas con otros enemigos.** Un zombi que te pierde va al último sitio donde te vio; no se queda quieto. El humo sirve para reanimar o escapar, pero disparar desde dentro los atrae, y no anula los eventos en que todos van a por alguien. La cegadora los despista. La cámara dura toda la oleada y avisa de lo que viene tras las paredes.

## 5. Que se entienda

- **Por qué has muerto**, en una línea: «estabas cegado», «te vio su cámara», «a través del humo». Dice la causa, nunca el sitio. La repetición también enseña los aparatos.
- **Pistas** de una línea, una por vida, que desaparecen cuando haces lo que dicen.
- **Nada depende solo del color**: cámara propia, círculo; rival, rombo. La ceguera oscurece, sin destellos blancos.
- Los **bots** usan los aparatos y también los sufren: ven con la misma función que el servidor.

## 6. Qué pasa con lo que ya hay

| Pieza | Qué se hace |
|---|---|
| Barricada, señuelo y alarma | Se retiran a la vez que entra el humo, para no tener dos sistemas |
| Bidón | Deja de llevarse encima y pasa a estar fijo en dos mapas. Su logro sigue siendo posible |
| Cartas de ronda | Se quedan. «Doble ración» da dos usos, con una sola cámara a la vez |
| Ventajas y eventos de Zombies | Se quedan |
| Cono de visión, ruido aproximado | Se quedan: todo lo demás se apoya en ellos. Caminar en silencio se cambió después por apuntar ([D5](./decisions.md#apuntar)) |

## 7. Pactos (después de probar los aparatos)

Solo en **Último en pie** y como opción de la sala: cartas, pactos o nada.

- Elige **quien menos rondas ha ganado**, no todos los que pierden: con ocho jugadores serían siete de cada ocho.
- Se elige mientras se mira el resto de la ronda. Tres como mucho; el cuarto sustituye a uno.
- Se empieza con ocho que cambien duraciones, radios, ruido, vida o cargas. Las balas que rebotan quedan para después: son lo más caro en red.
- La pega tiene que notarse con todas las armas. Quitar 10 de vida no cambia nada con pistola ni rifle.

**En Zombies no, de momento.** Ya hay ventajas, caja, eventos y oleadas con tema, y la pausa no da para leer tres cartas.

## 8. Controles

| Tecla | Acción |
|---|---|
| WASD, R, clic izquierdo | Moverse, recargar, disparar |
| Clic derecho o Shift | Apuntar |
| **E** | Usar, comprar y reanimar |
| **Q** y **F** | Aparatos 1 y 2 |
| **1 y 2**, o la rueda | Armas |
| T | Marcar un sitio al equipo |
| Espacio | Libre |

El bloque entero se arrastra por el teclado, y hay una posición para zurdos ya reflejada (IJKL). Los avisos enseñan siempre la tecla real. Teclas y aparatos cambian en la misma versión, con un aviso la primera vez.

## 9. Orden

| Paso | Qué entra | |
|---|---|---|
| 0 | Fusionar lo que está a medias: controles, ritmo de Zombies y la vista 3D como opción | |
| 1 | Teclas nuevas, **humo** y fuera los objetos, en Último en pie | Hecho |
| 2 | **Cegadora** y **cámara**; recarga en todos los modos con reaparición; causa de la muerte; tres conjuntos | **Se juega con amigos y se decide si seguir** |
| 3 | Aparatos en Zombies | Se juega |
| 4 | Estilo elegido y 3D definitivo. El arte de los aparatos se hace una vez, aquí | |
| 5 | Pactos | Se juega |
| 6 | Mapas con hierba y suelos que suenan, segunda tanda de aparatos, medallas, historia con amigos | |

El paso 4 avanza en paralelo: no depende de los demás, salvo para el dibujo final de los aparatos.

**Cuándo parar en el paso 2**: si cada persona usa menos de un aparato cada dos vidas, o no sabe explicar más de un tercio de sus muertes. El resumen de la partida lo apunta, separando personas de bots.

**Fuera por ahora**: el impulso, las trampas con interruptor, el pase de temporada y los personajes con habilidades.

## 10. Trampas

- Una sola función del servidor decide **qué puede saber A de B**, con paredes, mirada, humo, ceguera y cámaras. La usan la red y los bots, y más adelante la hierba.
- El margen de 65 px con que se anticipa a quien asoma vale para paredes, no para humo: un programa vería a dos de cada tres escondidos. En el humo se usa la velocidad real del rival, y a quien está quieto no se le envía nunca.
- `tools/teams8.sh` lanzará aparatos y fallará si alguien recibe lo que no le toca.
- **Sin resolver**: un programa puede anular la dispersión de las balas, porque sale de datos que conoce ([#139](https://github.com/rubenhig/ZombieBox/issues/139)). Ningún aparato se apoya en ella.
