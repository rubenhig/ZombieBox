# Guía visual provisional

Para el MVP. El estilo definitivo se decide en M9. Para ver el resultado: `tools/screens.sh`.

**Orden de lectura**: primero los personajes y las balas, luego las paredes, y al final el suelo.

| Elemento | Cómo se ve |
|---|---|
| Suelo | Madera apagada: es fondo y no debe competir |
| Paredes | Azul grisáceo con borde claro, siempre visibles, por encima de la niebla |
| Zona sin visión | Oscura; el suelo se intuye. El borde es nítido tras una pared |
| Jugadores | Un personaje distinto cada uno, con sombra. Los rivales llevan su nombre: no se depende solo del color |
| Balas | Amarillo con borde oscuro |
| Daño y muerte | Rojo: destello, salpicadura, bordes de la pantalla, arco hacia el origen del disparo y cuerpo en el suelo 10 s |
| Interfaz | Oscura, con ámbar para lo principal y lo elegido, y rojo para el peligro. Cantos rectos, títulos en mayúsculas gruesas (`scripts/UI/Ui.cs`) |
| Menú | De fondo, el juego: tu personaje a oscuras con una linterna que da sombras, y zombies que llegan. El centro se deja libre |

**Mirilla**: su abertura es la dispersión real del arma, así que se ve que correr hace fallar y que al pararse tarda 200 ms en cerrarse.

**Reglas**: los efectos no mueven al personaje ni sus colisiones, y ninguno aparece donde el jugador no ve.

## Recursos

| Recurso | Origen | Licencia |
|---|---|---|
| Personajes y suelo | [Top-down Shooter, de Kenney](https://kenney.nl) (`kenney_top-down-shooter/`) | CC0 |
| Retratos grandes | Los mismos personajes, sacados de su versión vectorial | CC0 |
| Sonidos | Generados con `tools/make_sounds.py` | Propios |
| Letras (`assets/fonts/`, cada una con su licencia al lado) | [Barlow Condensed](https://github.com/jpt/barlow), [B612 Mono](https://github.com/polarsys/b612), [VT323](https://fonts.google.com/specimen/VT323) y [Overpass](https://github.com/RedHatOfficial/Overpass) | SIL OFL 1.1 |
| Efectos, mirilla e interfaz | Dibujados por código | Propios |
| Armas y aparatos de la vista 3D | Modelos propios, hechos con Blender (`assets/models/weapons/`, `assets/models/gadgets/`) | Propios |
| Personajes de la vista 3D | Modelos y colores propios, hechos con Blender. Esqueleto y animaciones de [KayKit Adventurers y Skeletons, de Kay Lousberg](https://kaylousberg.com) (`assets/models/characters/`, aligerados con `tools/slim_glb.py`) | Propios y CC0 |
| Texturas de suelo y pared de la vista 3D | [ambientCG](https://ambientcg.com) (`assets/textures/surfaces/`) | CC0 |

## Vista 3D

Es como se ve el juego en todos los modos. F3 pasa a la de antes, en 2D, y vuelve sin dejar de jugar; `--view2d` empieza en ella. Imágenes y vídeo con bots: `tools/view3d.sh carpeta`.

- **Solo dibujo** (`scripts/View3D/`): lee el estado 2D. Reglas, física, red y servidor no cambian. En un servidor no se crea.
- **La vista es luz**: lo que se ve está iluminado, como si la mirada fuera la lámpara. Lo que no, es el mismo sitio más apagado y algo más frío, nunca negro. La luz cae con la distancia, pero a los personajes no los apaga: un rival visible al fondo se ve bien.
- **El decorado de un mapa** está en `MapTheme.cs`: colores, tipo de pared, suelos y en qué se convierte cada bloque. Cada objeto (`Scenery*.cs`) ocupa justo lo que la pared a la que sustituye y llega a la misma altura: lo que se ve es lo que para las balas. Lo de encima sube como mucho 5 px.
- **Mapas con sitios** (Calle Mayor y Estación): `Blocks` dice qué es cada bloque por casillas, para que en el bar haya una barra, y cada sitio de `Places` lleva su suelo y su nombre escrito en él. El nombre busca solo un hueco lejos de banderas y zonas. Si se cambia el plano hay que cambiar `Blocks`: lo avisa `MapTest`. Fotos sin partida: `tools/scenery-view3d.sh carpeta street station`.
- **No enseña nada nuevo**: la sombra es la niebla de 2D, proyectada, y nadie se dibuja, ni da sombra ni luz, fuera de lo que cabría en la pantalla 2D.
- **Apuntar**: las balas se dibujan a la altura del arma y el ratón se busca en ese mismo plano. La bala pasa por la mirilla.
- **Marcar**: se señala el suelo, salvo con el ratón sobre un rival, un compañero caído o una bandera: entonces cuenta la altura en que el rayo pasa más cerca (`View3D.Pointed`). Apuntando al cuerpo, el suelo de detrás queda a unos 50 px. Lo comprueba `tools/marks.sh` con rivales que corren.
- **Personajes**: qué modelo y qué colores lleva cada aspecto están solo en `CharacterModels.cs`. Vale cualquiera con el esqueleto de KayKit y los mismos nombres de animación. Un solo `survivor.glb` sirve para todos: cambian la cabeza y la imagen con sus colores, y lleva la marca de compañero o de rival.
- **Por equipos**: compañeros con el traje azul y aro; rivales de naranja y rombo abierto (`TeamLook.cs`). Cada uno conserva su cabeza. `--own-suits` deja a cada cual con su color, para comparar.
- **Humo**: una lámina en el suelo del tamaño de la regla, y otra en los tejados; cada píxel recorre la nube por dentro (`smoke.gdshader`). Los costados de las paredes que quedan dentro los tapa su propio material (`smoked.gdshaderinc`). Nunca se pinta sobre un personaje.
- **Alcances** (cegadora, cámara): un trozo de suelo recortado por las paredes, con rayos la cegadora y ondas la cámara (`reach.gdshader`, `Reaches3D`). Ámbar si puede cegarte, azul si es de los tuyos, gris si está apagada. Lo que alcanza una cámara rival no se dibuja: solo se ve su pie, en rojo.
- **Marcas del equipo**: un aro con cortina en el suelo, que se vacía con el tiempo (`Gadgets3D`), y debajo lo que dice y de quién es, sobre la pantalla (`MarkOverlay`, igual en 2D). Encima quedan el personaje y su nombre.
- **Flechas del borde**, de marcas y de la cámara espía: `ScreenEdge.Place` las mete hacia dentro si ahí está el reloj, el marcador, la vida, los aparatos (`HUD.Written`) o quien juega, sin cambiar la dirección. Flechas y marcas van debajo del menú y del marcador final.
- **Lo más alocado de Zombies** (`Wild3D.cs`; fotos: `tools/wild3d.sh carpeta`):
  - El muñeco es una caja sorpresa. La cabeza bota con cada dos notas de su canción (`Tune` hace la misma cuenta que `music_box` en `tools/make_sounds.py`: si cambia una, hay que cambiar la otra) y suelta notas de colores que asoman por encima de los zombies. En el suelo, en rojo, hasta dónde revienta y un aro que se cierra al acabar. En el último segundo se enciende a golpes.
  - Las granadas botan solo en el dibujo: en la regla van planas. La luz parpadea más deprisa según se acaba la mecha, y desde el primer tercio se ve hasta dónde llegan.
  - En una cadena, el bidón encendido se hincha, echa chispas y llena en naranja el círculo de su alcance: se ve por dónde va a seguir. Entre jugadores no: allí revientan como siempre.
- **Cegado**: casi negro todo menos lo de al lado, nunca blanco (`blind.gdshader`). Tapa el 3D entero, y además no se dibuja a nadie ni ninguna luz de fuera. Lo comprueba `PROBE=tricks3d tools/gadgets3d.sh`, que también hace las fotos.
- **Junto al borde del mapa** la cámara se pasa de él para que quien juega no quede bajo lo escrito en pantalla (`View3D.StepAside`). Solo aparece lo de fuera.
- **Armas**: `Guns3D.cs` carga el modelo con el nombre del recurso. Al añadir una, hay que poner dónde tiene la boca y cuántas manos pide. La Silenciada no echa fuego ni da luz: solo humo. De un rival se dibuja la que dice el servidor que lleva en la mano, y solo si se le ve.
- **El cañón apunta a donde van las balas**: el torso y las piernas llevan animaciones distintas, y `TorsoAim.cs` descuenta el giro de la cadera. Lo mide `PROBE=guns3d MAIN=heavy tools/gadgets3d.sh`, que también fotografía todas las armas en fila.

### Rendimiento

- **Calidad** (`Quality.cs`): cuatro niveles, de alta a mínima. El 3D se dibuja como mucho a 1080 líneas aunque la pantalla tenga más; el texto va aparte y sale nítido. Si muchos frames llegan tarde por culpa de la gráfica, baja sola, y sube un punto en cada partida que va bien. Si lo que va justo es el procesador no toca nada. En Ajustes se puede dejar fija.
- **F4** enseña los fps, el frame más lento del último segundo, lo que tarda la gráfica, el ping y la calidad en uso.
- **Nada de basura en cada frame**: el recolector de C# para el juego unos 20 ms. Hay que guardar los `StringName` y `NodePath`, y no llamar a `Session.Players`, `Viewed` o `Enemies.All` por cada personaje. `PICTURES=0 tools/view3d.sh carpeta` dice cuánta se crea y los tirones.
- **Muchos zombis**: los modelos van sin huesos de control ni pistas quietas (`slim_glb.py --lean`: de 123 pistas a 23 por animación), con menos triángulos de lejos y sin sombra de la mirada. `CLIENT_ARGS="--crowd 40"` en `tools/view3d.sh` pone zombis de mentira para medirlo.
- **Primera vez** (`Warmup.cs`): al cargar un mapa se dibuja de todo bajo el suelo, para que la gráfica no compile a mitad de un tiroteo.
