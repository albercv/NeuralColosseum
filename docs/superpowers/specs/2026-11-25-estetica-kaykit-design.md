# Estética: personajes, animaciones, escenario y efectos (KayKit) — diseño

*2026-11-25. El propietario pidió empezar ya la estética («animaciones, personajes») y aprobó el estilo KayKit. Investigación de recursos y licencias: `docs/notes/2026-11-25-assets-estetica.md`. Lo marcado **[decisión mía]** no se consultó y se puede corregir. Desarrolla el «3D low-poly» y la cámara isométrica del spec principal (§6).*

## 1. Para qué
Los vídeos que graba el propietario necesitan que se vea un juego, no cápsulas: personajes reconocibles que caminan, atacan, se defienden, reciben golpes y caen; un escenario de mazmorra; y efectos que se entiendan sin leer el texto.

**Éxito:** viendo un vídeo sin sonido se entiende quién ataca a quién, con qué y qué le pasa; cada luchador se distingue por su color de asiento; nada tapa el tablero ni el HUD.

**Anti-objetivos:** que la estética cambie el resultado de una partida (todo es visual; el núcleo de reglas no se toca); que la partida se vuelva lenta de ver (cada animación dura lo que dura hoy la pausa de ese evento, más o menos); recursos con licencias que impidan publicar el juego o monetizar los vídeos.

## 2. Recursos (aprobado: KayKit)
- **Personajes:** KayKit Adventurers (5 clases) y KayKit Skeletons, con KayKit Character Animations (mismo esqueleto). Todo CC0, en FBX. **[decisión mía]** Asiento → personaje fijo y distinto para los 8 asientos: Caballero, Bárbaro, Maga, Pícaro, Pícaro encapuchado, y para los asientos 6–8 los esqueletos Guerrero, Mago y Pícaro. El humano lleva siempre el Caballero si está sentado; los demás se corren.
- **Escenario:** KayKit Dungeon Remastered: losas para el suelo, bloques de muro para los muros, antorchas y algún adorno en el borde (fuera del tablero) para que la escena no quede vacía.
- **Efectos:** Kenney Particle Pack (CC0) con sistemas de partículas propios.
- **Descarga [decisión mía]:** los paquetes van dentro del proyecto en `Assets/ThirdParty/KayKit/` y `Assets/ThirdParty/Kenney/`, con su licencia al lado, y solo los archivos que se usan (no los paquetes enteros).
- No se usa Mixamo (no permite redistribuir los archivos) ni el Asset Store.

## 3. Personajes y color de asiento
- Cada luchador es su personaje KayKit, del tamaño de una casilla, mirando hacia donde se mueve o hacia su objetivo al atacar.
- **Color de asiento [decisión mía]:** el cuerpo no se tiñe, porque comparte una sola textura. Lleva un anillo de su color en el suelo bajo los pies (un poco brillante), y el cartel con el apodo y la barra de vida en su color, como ahora.
- El luchador activo tiene el anillo más brillante y pulsando.
- Eliminado: animación de muerte, y el cuerpo queda en el suelo en gris hasta el final de la partida.

## 4. Animaciones por evento **[decisión mía]**
| Lo que pasa | Animación | Efecto |
|---|---|---|
| Espera | reposo (idle) | — |
| Mover / ser empujado | andar mientras se desliza a la casilla; empujado: tropiezo | polvo al llegar |
| Golpe | ataque a una mano | chispas en el blanco |
| Golpe pesado | ataque a dos manos | chispas grandes y una sacudida corta de cámara |
| Empujón | patada o golpe de escudo | — |
| Flecha | disparo de arco | la flecha vuela en arco hasta el blanco |
| Bola de fuego | lanzar hechizo | bola que vuela y explota en 3×3; brasas en los quemados |
| Defenderse | bloqueo (se queda en guardia hasta su siguiente turno) | brillo azul suave |
| Curarse | interactuar o celebrar (no hay animación de beber) | destellos verdes |
| Recibir daño | golpe recibido | número flotante, como ahora |
| Ser eliminado | muerte | — |
| Pisar una trampa (cuando exista) | golpe recibido | efecto según trampa |
| Recoger un premio (cuando exista) | celebrar | destello del color del premio |

- La duración de cada evento sigue siendo la de hoy más o menos (de 0,15 a 0,6 s), para que una partida no se alargue.
- Si un clip no existe con ese nombre en el paquete, se usa el más parecido y se anota en el informe.

## 5. Escenario, luz y cámara
- Suelo de losas de mazmorra en dos tonos sutiles (se sigue leyendo la cuadrícula), muros de bloque, antorchas con luz cálida en el borde y una luz principal suave con sombras.
- Las coordenadas del borde, la «N» y los carteles se mantienen legibles sobre el nuevo suelo.
- La cámara en rombo y la cámara de jugador se quedan como están; solo se añade la sacudida corta del golpe pesado. Los acercamientos en momentos clave (spec principal §6) van más adelante, con la repetición.

## 6. Premios y trampas
Se diseñan aparte (`2026-11-25-premios-trampas-design.md`) y se construyen en paralelo con formas provisionales. **[decisión mía]** Cuando las dos cosas estén juntas, cristal, poción, energía y trampas usan piezas del paquete de mazmorra (cofre, botellas, pinchos…) o una forma low-poly propia del mismo estilo; esa sustitución es el último paso de este trabajo.

## 7. Fuera de esto
Elección de luchador con clases distintas (spec principal §5.6), repetición con controles, acercamientos de cámara, sonido y música.

## 8. Cómo se comprueba
- Pruebas EditMode: cada tipo de evento elige su animación y su efecto, también con clips que faltan; asiento → personaje y color; el núcleo no cambia (el EventHash sigue igual).
- El juego compilado arranca y juega una partida de 8 bots sin errores en el registro.
- Prueba del propietario mirando la app: una partida con «Tú» y otra de 8 bots.

## 9. Decisiones tras la revisión del diseño **[decisiones mías; el propietario delegó: «tienes mi aprobación para todo»]**
1. **Qué llevan en las manos.** Cada personaje lleva el arma de su clase. Durante la acción se cambia el objeto de la mano: arco para la flecha, bastón (o mano con brillo) para la bola de fuego, arma a dos manos para el golpe pesado y escudo para defenderse y para el empujón. Al acabar vuelve al arma de su clase. Si las armas del paquete no son piezas sueltas que se puedan poner en la mano, se queda siempre el arma de clase, y la acción se reconoce por la animación y el efecto. Con personajes de unos 30–45 px de alto en pantalla, los efectos (flecha en vuelo, bola de fuego, escudo azul) son los que de verdad dicen «con qué».
2. **Rama y orden.** Este trabajo empieza cuando la tanda rápida (apodos, panel fijo, cámara de jugador) esté junta en `feat/tanda-rapida`. Corre en paralelo con premios y trampas. Para que no choquen:
   - premios y trampas dibujan sus formas provisionales en un archivo propio, sin tocar los personajes;
   - la estética no toca el núcleo de reglas: «el núcleo no cambia» se comprueba con que ningún archivo de `packages/` aparezca en su diff, no fijando un EventHash;
   - las filas de trampa y premio de §4 y la sustitución de §6 son el último paso, y solo se hacen cuando los dos trabajos estén juntos.
3. **Duración.** Es un presupuesto por acción, no un tope por evento: un ataque completo (preparación, vuelo e impacto) dura como mucho 0,9 s a velocidad normal, y moverse 0,25 s por casilla. Los clips se aceleran lo que haga falta. Una partida de 8 bots puede durar como mucho 1,5 veces lo que dura hoy.
