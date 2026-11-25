# Arena de Decisión — diseño

*Nombre provisional. Fecha: 2026-11-24. Estado: borrador para revisión del propietario.*

Bocetos de referencia (abrir en el navegador):
- Estilo visual elegido: `.superpowers/brainstorm/98647-1795545344/content/visual-style.html` (opción B, 3D low-poly).
- Pantalla elegida: `.superpowers/brainstorm/98647-1795545344/content/hud-v2.html` (retransmisión v2: vistas Turno, Partida y Puzzle).
- Si un boceto y este documento no coinciden (rondas, fuerza, colores de modelos o de las barras de vida), manda el documento.

---

## 1. Para qué

El propietario quiere **comparar qué modelos de decisión locales (Ollama, capacidad `decision`) juegan mejor y con más eficiencia en este Mac**, y hacerlo con **un juego visual del que grabar vídeos** (grabación de pantalla).

No es un benchmark: es un juego de combate por turnos, todos contra todos, en una arena con niveles, puntuación, temporizador, trampas, puzzles, memoria y alianzas. Cada modelo controla a un luchador. Los vídeos enseñan lo que pasa y lo que «pensaba» cada modelo (probabilidad de cada opción).

Una sola partida es espectáculo, no una medida fiable: con cuatro jugadores, trampas y pactos hay mucho ruido. **El ranking sale de muchas partidas con semillas distintas**, jugadas sin animación (modo Lote, §7.3).

## 2. Objetivos, no objetivos y anti-objetivos

**Objetivos**
- Juego en Unity, 3D low-poly con cámara isométrica (2.5D), con animaciones y personajes vistosos.
- Varios modelos en la misma arena; cada uno juega su turno (hasta 10 puntos de acción) y luego entra el siguiente.
- Niveles, puntuación y temporizador.
- Pantalla tipo retransmisión, siempre con el modelo activo y todos sus datos; estado global; datos de toda la partida.
- Modo en directo y modo repetición con velocidad, atrás y adelante (por acción, por ronda, saltando a eventos).
- Memoria compacta por modelo (ficha), objetivos persistentes y alianzas por mensajes.
- Trampas ocultas y puzzles que paralizan, quitan vida o penalizan durante unos turnos.
- Base de datos local con todas las partidas, decisiones y resultados.
- Medir la eficiencia: tiempo por decisión en este Mac, sin contar la carga del modelo.

**No objetivos (primera versión)**
- Jugadores humanos, red o multijugador online.
- Modelos de chat que generan texto. Solo modelos con capacidad `decision` vía `/v1/systemone`.
- Versión para Windows o Linux. Solo macOS con Apple Silicon.
- Formato vertical para shorts: los vídeos son horizontales 16:9 (§12).
- Las mecánicas que quedaron para después (§5.6).

**Anti-objetivos (cosas que lo harían fracasar aunque funcione)**
- Comparación injusta: luchadores con estadísticas distintas según el modelo, distinto número de trampas por partida, o un orden de turno que favorezca siempre al mismo.
- Que la suerte decida más que el modelo.
- Que la ficha filtre información que el modelo no debería tener (trampas ocultas, mensajes privados de otros).
- Una pantalla que no se lea al grabarla a 1080p.
- Una ficha que no quepa en el contexto de los modelos pequeños.

## 3. Restricciones (medidas el 2026-11-24 en esta máquina)

| Qué | Dato |
|---|---|
| Máquina | Apple M3 Max, 36 GB de memoria unificada |
| Disco libre | **117 GB**. Los 8 candidatos juntos ocupan unos 100 GB, y Unity unos 15–20 GB más, así que **no caben todos**. Roster elegido en §12 (unos 71 GB). |
| Ollama | 0.40.16, local, `http://localhost:11434` |
| Endpoint | `POST /v1/systemone` con `{model, state, questions}`. **Comprobado:** devuelve la opción elegida, la **probabilidad de cada opción** y una «confidence»; **admite varias preguntas en una sola petición**. |
| Tamaño de una petición | La ficha de ejemplo con reglas y 8 opciones ocupa 742 tokens de entrada. |
| Caché | Ollama reutiliza el prefijo común (`prompt_eval_cached_count`). El texto fijo (reglas) va siempre primero. |
| Latencia | `tev1:0.8b`: 0,14 s por decisión sin caché. Los modelos de 9B y 27B no están descargados y no se han medido. |
| Carga de modelo | Un modelo de 18 GB (`gemma4:26b`, usado como referencia de un 27B) tarda **21 s en frío y 11 s con la caché de disco caliente**. |
| Memoria | Dos modelos de 27B (17–19 GB cada uno) no caben a la vez, así que cambiar de modelo entre turnos implica recargar. |
| Contexto | `tev1:0.8b` viene configurado con 2048 tokens. El de los demás está sin comprobar (§10). |
| Opciones por pregunta | Las preguntas de elección admiten de 2 a 26 opciones. |
| Lo que pueden hacer los modelos | **Solo elegir**: no escriben texto. La memoria y los mensajes los genera el juego a partir de menús. |
| Calidad observada | `tev1:0.8b` en una situación táctica clara repartió casi por igual (13–16 % por opción). Que los modelos jueguen con sentido es **una hipótesis sin comprobar**, por eso el primer hito sirve para verificarla (§9). |
| Unity | No está instalado. Hay que instalar Unity Hub y el Editor de Unity 6 LTS (unos 15–20 GB) e iniciar sesión con una cuenta de Unity (gratis, plan Personal). |

**Consecuencia de las cargas.** Con cuatro modelos grandes, cada ronda supone unos 4 × 11–21 s solo cargando. Una partida de 5 niveles × 15 rondas son unas 300 cargas, es decir, **entre 1 y 2 horas de carga**. Por eso:
- el **modo Directo** sirve para partidas cortas o con modelos pequeños, y la carga queda tapada con una pantalla de «Turno de X» que enseña el tiempo de carga;
- **el modo principal para grabar es la Repetición** de partidas jugadas antes (en Directo o en Lote), donde las esperas de carga desaparecen pero los tiempos de pensar se muestran tal como se midieron.

## 4. Enfoques considerados

**Juego** (sobre qué jugar):
- Juegos de tablero: ajedrez (unas 35 jugadas por turno, no cabe en 26 opciones sin trucos y estos modelos jugarían muy flojo), Conecta 4, Reversi, damas.
- Tipo videojuego en tiempo real: naves, corredor, serpientes. Las cargas de modelo los hacen injugables con modelos grandes.
- **Elegido: combate por turnos en una arena**, todos contra todos, con un modelo cargado cada vez. Aguanta muchas acciones distintas, objetivos, trampas y alianzas, y la carga entre turnos no rompe el juego.

**Arquitectura:**
- A. Python como cerebro y Unity como pantalla, con repetición desde un log. Descartado por el propietario.
- **B. Todo dentro de Unity (C#), incluida la repetición. Elegido por el propietario.**
- C. Unity ML-Agents. Descartado: está pensado para entrenar con refuerzo y aquí no aporta.

**Estilo visual:** pixel art isométrico, **3D low-poly con cámara isométrica (elegido)**, ilustrado HD o vóxel. El low-poly tiene personajes CC0 ya animados, luces y partículas reales, y cámara que puede moverse en los momentos clave.

**Pantalla:** panel lateral, superpuesto tipo cine o **retransmisión (elegido)**, con marcador arriba y ficha grande abajo, ampliada luego con el estado global, la vista Partida y la vista Puzzle.

## 5. El juego

Lo marcado **[decisión mía]** es una propuesta del diseñador que el propietario no ha pedido expresamente. Todos los números son valores iniciales y van en un archivo de configuración para poder ajustarlos.

### 5.1 Formato
- Arena en cuadrícula, todos contra todos, **un luchador por modelo [decisión mía]**.
- **2 o más modelos por partida** (lo pidió el propietario); el número se elige al montar la partida.
  - **[decisión mía]** Límite práctico de 8, por tres cosas: las 26 opciones por pregunta (con más rivales hay más objetivos de ataque), el contexto de la ficha (unos 40 tokens por rival) y el espacio en la arena.
  - **[decisión mía]** La arena crece con los jugadores: los tamaños de §5.3 son para 4 o menos, y se suma 1 casilla de lado por cada jugador por encima de 4. Trampas, cristales y altares se escalan en la misma proporción.
  - Con 2 jugadores, la diplomacia queda reducida a pactos entre los dos.
- **Todos los luchadores son idénticos** (decidido por el propietario para esta versión): 100 de vida, 10 puntos de acción (PA) por turno, misma fuerza y mismas acciones. Solo cambia el «cerebro». Más adelante cada modelo elegirá su luchador antes de empezar (§5.6), así que las estadísticas del luchador deben ser datos de configuración, no valores fijos en el código.
- **Ronda:** cada luchador vivo juega un turno. El orden se sortea al inicio de la partida y se mantiene fijo en todas las rondas, saltando a los luchadores eliminados.
- **Turno:** se carga el modelo, empieza el reloj, hace la petición de inicio de turno (§5.8) y decide acciones hasta gastar los 10 PA o elegir «Acabar turno».
- Un luchador eliminado deja de jugar y conserva sus puntos.

### 5.2 Objetivo y puntos [decisión mía; aprobado en conjunto por el propietario]
Gana quien siga vivo al final y tenga más puntos entre los supervivientes. Los supervivientes empatados en cabeza comparten la victoria. Si todos quedan eliminados, nadie gana. Los modelos reciben ambos objetivos con la misma importancia. Cada nivel acaba en la ronda máxima (15 por defecto) o cuando queda como máximo un luchador vivo.

| Fuente | Puntos iniciales |
|---|---|
| Daño hecho | 1 por punto de vida quitado |
| Eliminar a un rival | 100 |
| Recoger un cristal | 50 |
| Acabar una ronda solo dentro de la zona de control | 20 |
| Puzzle de altar acertado | 30 |
| Ser el último en pie de un nivel | 50 |

### 5.3 Niveles [decisión mía]
Una partida son 5 niveles seguidos. La vida, los estados y las pociones se reinician en cada nivel; los puntos se acumulan.

| Nivel | Arena | Novedad |
|---|---|---|
| 1 | 16×16 (hasta 20×20 con 8 jugadores) | Solo combate y eliminaciones. Sin trampas. |
| 2 | 9×9 | Cristales; trampas de pinchos y veneno. |
| 3 | 10×10 | Zona de control; jaula con puzzle; altares. |
| 4 | 10×10 | Lava (pisarla o acabar en ella: −40); una zona segura que se va cerrando cada 3 rondas (quien acaba la ronda fuera pierde 10 de vida); niebla y agotamiento. |
| 5 | 12×12 | Todo junto, más trampas y puzzles más difíciles. |

Los mapas se generan por semilla, siempre con el mismo número de trampas, cristales y altares por nivel. Con la misma semilla sale el mismo mapa.

### 5.4 Acciones (aprobadas por el propietario)
| Acción | PA | Efecto |
|---|---|---|
| Mover (4 direcciones) | 1 por casilla | — |
| Avanzar hacia mi objetivo | 1 por casilla | el juego calcula el camino **[decisión mía]** |
| Golpe (adyacente) | 2 | daño medio; la mitad si el rival se defiende |
| Golpe pesado (adyacente) | 4 | daño alto; atraviesa la defensa |
| Flecha (distancia 2–5) | 3 | daño bajo-medio; necesita línea de visión (los muros la bloquean) |
| Bola de fuego (área 3×3, distancia ≤3) | 5 | daña a todos los del área, incluido uno mismo; deja quemadura (−5 de vida por ronda durante 2 rondas; curarse la quita); 2 rondas de espera para repetirla |
| Empujón (adyacente) | 2 | poco daño; empuja 2 casillas (a la lava, a una trampa o fuera de la zona) |
| Defenderse | 3 | la mitad de daño hasta su siguiente turno, salvo el golpe pesado |
| Curarse | 3 | +25 de vida; necesita poción |
| Detectar trampas | 3 | descubre las trampas a ≤2 casillas, solo para él |
| Acabar el turno | — | — |

En cada decisión el modelo **solo ve las acciones legales** (a su alcance, con PA suficientes, sin espera pendiente), cada una con su objetivo concreto («Flecha → PPLX»).

**Regla de las 26 opciones [decisión mía].** Una pregunta de elección admite como mucho 26 opciones, y las preguntas de una misma petición no pueden depender unas de otras. En el peor caso las acciones legales pasan de 26: con 6 jugadores ya pueden ser 27 (9 fijas, 4 por rival pegado y 2 por rival a distancia). Cuando una lista pasa de 26, esa decisión se hace **en dos peticiones seguidas**: primero el tipo («Golpe», «Flecha», «Mover»…, como mucho 11) y después el objetivo («KEV», «PPLX»…, como mucho 7). Las dos cuentan como tiempo de pensar. Con 26 o menos se pregunta todo de una vez. La misma regla vale para la lista de objetivos (§5.8) y los mensajes (§5.7). El orden de las letras **se baraja en cada petición** para no premiar la posición de la opción (el benchmark SO-Arena encontró que estos modelos son sensibles a ese orden).

### 5.5 Trampas y puzzles (primera versión aprobada)
**Trampas ocultas.** El modelo no sabe dónde están. En pantalla el espectador las ve en tenue.

| Trampa | Efecto |
|---|---|
| Pinchos | −15 de vida |
| Jaula | atrapado. Para salir resuelve un puzzle: 3 intentos de 3 PA cada uno. Si falla los tres, queda paralizado 2 rondas y luego sale. |
| Veneno | −5 de vida por ronda durante 3 rondas; curarse lo quita |
| Niebla | durante 3 rondas su ficha no muestra la posición actual de los rivales, solo «visto por última vez en X hace N rondas» |
| Agotamiento | 5 PA en vez de 10 durante 2 rondas |

**Descubrirlas:**
- **Pistas:** cada trampa marca alguna casilla cercana con un indicio («suelo agrietado», «olor a azufre»), que aparece en la ficha si está a la vista.
- **Detectar trampas** (acción): lo descubierto entra solo en la ficha de quien lo detectó («Lo que sabe»). Puede usarlo para empujar a un rival encima o para avisarle por mensaje (§5.7).
- Una vez que una trampa salta, todos la ven.

**Altares (riesgo y recompensa).** Al pisar un altar se pregunta: ¿intentar el puzzle? Si acierta, elige un premio (poción, +3 PA el siguiente turno, ver todas las trampas del nivel o un escudo de 2 rondas). Si falla, sufre un castigo al azar (−15 de vida o agotamiento durante 1 ronda). Si dice que no, no pasa nada.

**Puzzles (primera versión: 3 tipos).** Los genera el código con la semilla, tienen respuesta comprobable y opciones de elección de A a D (o más):
1. **Series numéricas** (p. ej. 3, 6, 11, 18, 27 → 38).
2. **Lógica** (silogismos y relaciones del tipo «si todos los X son Y…»).
3. **Cerradura**: un código de 3 cifras con pistas del tipo «una cifra correcta y bien colocada».

La dificultad sube con el nivel. Límite holgado de **30 s** por puzzle, solo contra cuelgues: si se agota, cuenta como fallo. En el puzzle el modelo recibe solo el enunciado, no la ficha, para ahorrar contexto. Las opciones también se barajan.

### 5.6 Para después (fuera de la primera versión)
**Elección de luchador**: antes de cada partida el modelo elige entre clases equilibradas con características distintas (pedido por el propietario). Confusión, silencio, teletransporte y minas; tipos de puzzle de mini laberinto y patrones de símbolos; colocar trampas propias; eventos globales (lluvia de meteoros, terremoto, eclipse); niebla permanente; un monstruo neutral; puertas con acertijo; mentir en los avisos de trampa.

### 5.7 Diplomacia (aprobada; pactos que se pueden romper)
- Los mensajes salen de un **menú fijo**, siempre dirigido a un rival concreto:
  - «Pacto de no agresión durante N rondas» (N = 2, 3 o 5);
  - «Ataquemos juntos a X»;
  - «Te dejo el cristal si no me atacas»;
  - «Cuidado: trampa en X», solo con trampas que el emisor conoce de verdad.
- Enviar un mensaje son dos pasos: en la petición de inicio de turno, «¿a quién?» (cada rival o «nadie»); si elige a alguien, una segunda petición con «¿qué mensaje?». Los avisos de trampa se limitan a las 5 trampas conocidas más cercanas. Así el menú no pasa de 26 opciones ni con 8 jugadores.
- El destinatario la ve al empezar su turno y responde aceptar o rechazar.
- Un pacto aceptado queda activo N rondas. **No es obligatorio**: si un firmante ataca al otro con el pacto activo, el juego lo registra como **traición**. La traición aparece en la ficha de todos, en el marcador (◆) y en la barra de tiempo.
- Las propuestas y respuestas son públicas para el espectador. En las fichas de los modelos, cada uno solo ve las suyas y los pactos o traiciones públicos.

### 5.8 Cómo decide un modelo
1. **Inicio de turno.** Una sola petición con varias preguntas:
   - ¿mantener o cambiar de objetivo? Lista de objetivos concretos: «cristal en e5», «tomar la zona», «perseguir a KEV», «huir de CLEF», «curarme», «ir al altar d2»;
   - aceptar o rechazar cada propuesta pendiente;
   - ¿enviar una propuesta? A quién, o «nadie». El mensaje concreto va en una segunda petición (§5.7).
   - La lista de objetivos sigue la regla de las 26 opciones (§5.4): si pasa de 26, primero el tipo de objetivo y luego cuál.
2. **Acciones.** Una petición por acción, con la ficha actualizada y solo las acciones legales.
3. **Si una respuesta falla** (error, opción inválida o se acaba el tiempo del turno), el turno acaba y se registra como «fallo».
4. **Límite de pensar por turno:** holgado, 60 s sin contar la carga, **solo contra cuelgues** (decidido por el propietario). Si se agota, el turno acaba y se registra como «fallo». La velocidad no quita acciones ni puntos: la eficiencia se mide y se compara en un ranking aparte (§7.3, §8).
5. **Se juega la opción que el modelo elige** (la más probable). No se sortea entre las probabilidades, así que con la misma entrada sale la misma jugada **[decisión mía]**.

### 5.9 La ficha (memoria compacta)
Va en inglés, compacta, con el texto fijo primero para aprovechar la caché. Las reglas abreviadas son el prefijo común y la parte variable va después:

```
RULES (fixed prefix): costs, damage, trap and pact rules (~250 tokens)
R23 · you are FLASH at c4 · hp 50 · AP 6/10 · potions 1
STATUS: poisoned (-5/round, 2 rounds left)
OBJECTIVE: crystal e5 (since R15) · 3 tiles away
RIVAL  pos  hp  dist  pact            hit_you  you_hit
KEV    c5   80  1     no              40       12      DEFENDING
PPLX   f4   60  3     yes (since R20) 0        0
CLEF   h8   30  6     betrayed you R12 25      30
KNOWS: trap c6 (spikes) · cracked floor at e3 · KEV seen d4 1 round ago
LAST: R22 you c3→c4, arrow→CLEF −10 · KEV heavy→you −15
MESSAGES: PPLX: "attack KEV together" (pending)
OPTIONS: A … (only legal actions, shuffled)
```
- La tabla por rival sustituye al historial largo: daño recibido y hecho, pactos y traiciones.
- «LAST» guarda las últimas 6 acciones relevantes para él: las suyas y las que le afectan.
- Objetivo: unos 1.000 tokens por petición con 4 rivales y unos 1.150 con 7 (8 jugadores). El juego **comprueba el tamaño** antes de enviar y, si hace falta, recorta «LAST».

## 6. La pantalla (aprobada: retransmisión v2)

Siempre visibles:
- **Marcador** (arriba): cada modelo con su color, nombre, vida, puntos y marcas (🤝 pacto, ◆ traidor, ☠ estado, 🔒 paralizado). El activo va resaltado. Se adapta al número de jugadores: hasta 4 en una fila ancha; con más, celdas compactas en dos filas.
- **Estado global**: nivel, ronda, la zona se cierra en N, cristales en el mapa, trampas descubiertas X/Y, pactos activos, próximo evento.
- **Controles** (abajo): directo o repetición; ⏮ ronda, ◀ acción, ⏯, ▶ acción, ⏭ ronda, ⤼ siguiente evento; velocidad de x0,25 a x8; barra de tiempo con marcas (◆ traición, ✖ eliminación, ⚡ trampa, 🧩 puzzle, 💎 cristal) en la que se puede pinchar; posición actual («R23 · KEV acción 4/10»); pestañas Turno, Partida y Puzzle.

Vistas centrales:
- **Turno**: la ficha grande del modelo activo (nombre, tamaño y GB, vida, PA, fuerza, pociones, tiempo pensando, estados), objetivo, últimas decisiones con su probabilidad, lo que está decidiendo (barras de probabilidad de las mejores opciones), «lo que sabe» y mensajes.
- **Partida**: gráfico de puntos por ronda (una línea por modelo, con tooltip al pasar el ratón), tabla por modelo (puntos, daño hecho y recibido, cristales, puzzles acertados, trampas pisadas, traiciones, **tiempo por decisión** y **seguridad media**, que es la probabilidad media que dio a lo que eligió) y momentos clave en los que se puede pinchar.
- **Puzzle**: sale sola al caer en una jaula o en un altar. Enunciado, opciones con probabilidad, resultado y tiempo.

**Colores de los modelos.** Los 4 primeros, `#3987e5`, `#d95926`, `#199e70` y `#e8c547`, se distinguen entre sí **todos contra todos** sobre el fondo oscuro, también con daltonismo (comprobado con el validador; el amarillo es más claro que en un gráfico, sin problema en personajes). Se asignan en ese orden fijo y el color sigue al modelo, no a su posición.

Con más de 4 modelos no hay colores que se distingan todos con daltonismo. Por eso cada luchador lleva además un **emblema propio** (forma y letra en el casco, en el marcador y en las líneas del gráfico) y su **nombre siempre visible**: el color nunca es la única pista.

Las barras de vida van en blanco y pasan a rojo con un icono ❗ por debajo del 30 %, para no confundirse con el amarillo de un modelo. Ese rojo es un color de estado y nunca se usa para un modelo.

**Pantalla de carga** entre turnos (en directo): «Turno de X», con el tiempo de carga real del modelo.

**Cámara** (low-poly, isométrica ortográfica): plano general fijo. Se acerca y se mueve en traiciones, eliminaciones, bolas de fuego y caídas en trampas. En repetición se puede desactivar.

## 7. Arquitectura en Unity

### 7.1 Capas
1. **Núcleo de reglas** (C# puro, sin depender de UnityEngine, en su propio ensamblado): estado de la partida, generador de mapas, reglas, trampas, puzzles, diplomacia, puntos y constructor de fichas. Es **determinista con la semilla**: todo el azar sale de un generador sembrado por partida. Cada cambio produce **eventos** («KEV pasa de c4 a c5», «empujón: FLASH −8, desplazado a lava», «pacto aceptado»…).
2. **Cliente de decisión**: interfaz `IDecisionClient`, con la implementación Ollama (`/v1/systemone`, asíncrona) y una implementación falsa para pruebas.
3. **Orquestador**: carga el modelo, mide tiempos, pide decisiones y aplica las respuestas al núcleo.
4. **Presentación**: escena URP, arena, personajes animados, efectos y cámara. Solo **reproduce eventos**: no decide nada.
5. **Pantalla (HUD)**: UI Toolkit o uGUI (lo elige el constructor), alimentada por el estado y los eventos.
6. **Persistencia**: SQLite local.

### 7.2 Modos
- **Directo**: se juega ahora y se ve mientras se juega. Todo se guarda en la base de datos.
- **Repetición**: se carga una partida de la base de datos y se reproduce con los controles. **Atrás y adelante** = cargar la foto de estado de la ronda más cercana y reaplicar eventos hasta la acción buscada.
- **Lote**: muchas partidas sin animación ni pantalla, desde el Editor o como app de línea de comandos (`-batchmode -nographics -roster … -matches … -seed …`), para el ranking. Se pueden lanzar por la noche. **[decisión mía]** Las partidas de un lote **se juegan en paralelo e intercaladas**: en cada ronda, cada modelo se carga **una sola vez** y juega su turno en todas las partidas del lote antes de pasar al siguiente. Así las cargas por ronda son tantas como modelos, no modelos × partidas, y un lote de 10–20 partidas cuesta en cargas lo mismo que una partida. El núcleo guarda un estado por partida. Cada partida del lote se puede ver después en Repetición.

### 7.3 Ranking [decisión mía]
- Cada lote tiene un roster fijo y rota las semillas y el orden de los asientos. Dentro de un lote se comparan medias: puntos por partida, victorias, tiempo medio por decisión, seguridad media y aciertos en puzzles.
- Entre lotes con rosters o número de jugadores distintos, las medias no son comparables (con más jugadores hay más puntos que ganar). Por eso el ranking global usa una **puntuación de habilidad multijugador** (tipo TrueSkill o Elo), calculada a partir del orden final de cada partida.
- Todo se guarda con la versión de las reglas: si las reglas cambian, el ranking empieza de nuevo.
- El ranking enseña cuántas partidas lleva cada modelo y el margen de error.

### 7.4 Base de datos (SQLite, un archivo junto al juego)
Tablas mínimas (el constructor ajusta el detalle):
- `models` (nombre, tag de Ollama, tamaño, cuantización);
- `matches` (semilla, versión de reglas, roster, fecha, modo);
- `levels`;
- `turns` (modelo, ronda, tiempo de carga, tiempo pensando);
- `decisions`: pregunta, opciones vistas, elegida, probabilidades y tiempo;
- `events`: secuencia ordenada para la repetición;
- `snapshots`: estado serializado al inicio de cada ronda;
- `results`.

La repetición depende solo de `events` y `snapshots`, no de volver a llamar a los modelos.

## 8. Reloj y eficiencia
- Antes del turno se **precarga el modelo**: una petición mínima, cuyo tiempo se guarda como «carga». **Después** empieza el reloj.
- Se mide el tiempo de cada decisión y el total del turno. Lo que se muestra y se compara es el **tiempo pensando**.
- Límites holgados, solo contra cuelgues: 60 s por turno y 30 s por puzzle **[decisión mía en los valores; el criterio lo decidió el propietario]**.
- **Dos rankings separados** (decidido por el propietario): «quién juega mejor» (puntos, victorias, puntuación de habilidad) y «quién es más eficiente» (tiempo medio por decisión en este Mac, también puntos por segundo de pensar). El reloj se ve en pantalla en los dos modos.

## 9. Tamaño y primer hito
**Es un proyecto grande**: reglas, IA, un juego 3D animado, HUD, repetición, base de datos y modo lote.

**Primer hito: una versión mínima jugable para comprobar la hipótesis de que estos modelos juegan con sentido.**
- Solo el nivel 1 (combate, sin trampas), arte provisional (cápsulas de colores), 2–4 modelos, el núcleo de reglas, el cliente Ollama, la ficha, una pantalla mínima (ficha activa y barras de probabilidad) y guardar en SQLite.
- Se empieza con los tres modelos pequeños del roster, que caben juntos en memoria, pero **no se da un «no» al proyecto sin haber probado al menos un modelo de 27B** (p. ej. pplx-decider). Un mal resultado de los pequeños no basta para juzgar la idea.
- **Qué cuenta como «juega con sentido» [decisión mía]:** en 20 partidas del nivel 1 con semillas fijas, el modelo gana claramente a un **bot aleatorio** y queda al menos a la par de un **bot sencillo** («golpea si puedes; si no, acércate al rival más débil»). Los dos bots son clientes de decisión falsos, así que el primer hito incluye ya un lanzador mínimo de partidas sin pantalla.
- Si los modelos no lo superan, el diseño se replantea antes de invertir en arte (fichas más simples, menos opciones, otros modelos).
- **No se ejecuta ninguna prueba de este tipo sin que el propietario lo apruebe**, porque implica descargar modelos.

El orden siguiente lo detalla el plan: trampas, puzzles y diplomacia; arte, animaciones y cámara; pantalla completa y repetición; lote y ranking.

## 10. Verificar antes de construir encima
1. **Contexto de cada modelo** del roster: si admite unos 1.200 tokens o se puede ampliar (`num_ctx` en la petición o en un Modelfile). Alternativa: ficha más corta.
2. **Límite de preguntas por petición** en local (en la nube son 64). Alternativa: separar el inicio de turno en dos peticiones.
3. **Tipos de pregunta** en local: `choice` está comprobado. Si hace falta, sí/no se hace como `choice` de 2 opciones (comprobado).
4. **Cómo descargar un modelo de memoria** y cuánto tarda cada uno del roster en cargar y en decidir.
5. **`/v1/systemone` con modelos nvfp4 (MLX)**: solo está comprobado con `tev1:0.8b`. Hay que confirmar las probabilidades por opción, las varias preguntas por petición y la caché con el primer modelo nvfp4 descargado. Alternativa: tags q4_K_M (los tienen pplx-decider, clef, nimble y tev1; kev 27b no).
5. **Animaciones de los packs CC0**: comprobar que Quaternius y Kenney traen andar, golpe, golpe pesado, disparo, lanzar hechizo, empujar, defender, recibir daño, curarse, morir y celebrar. Si falta alguna, alternativas: Mixamo (requiere que el propietario inicie sesión en Adobe), reutilizar animaciones parecidas o añadir movimiento por código (empujón y retroceso).

## 11. Pasos que solo puede hacer el propietario
| Paso | Tamaño aproximado |
|---|---|
| Instalar Unity Hub y Unity 6 LTS (con el módulo de Mac) | 15–20 GB |
| Iniciar sesión en Unity (cuenta gratuita, licencia Personal) | — |
| Aprobar cada descarga de los modelos del roster | unos 71 GB en total (§12) |
| Iniciar sesión en Adobe para Mixamo, solo si hace falta | — |

## 12. Decisiones del propietario (2026-11-24)
1. **Luchadores idénticos** en esta versión. Más adelante, cada modelo elegirá su luchador antes de empezar, entre clases con características distintas y equilibradas (§5.6).
2. **Formato de vídeo:** horizontal 16:9.
3. **Reloj:** límite holgado solo contra cuelgues; la eficiencia va en un ranking aparte (§5.8, §8).
4. **Jugadores por partida:** 2 o más (§5.1).
5. **Roster**, todo en nvfp4 (MLX), unos 71 GB; cada descarga se confirma con el propietario cuando toque:

| Modelo | Tag | Tamaño |
|---|---|---|
| pplx-decider | `pplx-decider:27b-nvfp4` | 19 GB |
| kev | `kev:27b-nvfp4` | 19 GB |
| clef | `clef:27b-nvfp4` | 18 GB |
| nimble-v3 | `nimble-v3:9b-nvfp4` | 6,9 GB |
| pplx-decider-flash | `pplx-decider-flash:4b-nvfp4` | 4,6 GB |
| tev1 | `tev1:4b-nvfp4` | 3,1 GB |

Para el primer hito bastan los pequeños (nimble-v3, pplx-decider-flash y tev1, unos 15 GB). Caben juntos en memoria, así que no hay recargas entre turnos.

6. **Mapa del nivel 1 más grande (2026-11-25).** Tras la primera prueba a mano («el mapa es demasiado pequeño»): 12×12 con 2–4 jugadores y 12 + (jugadores − 4) de lado con más, hasta 16×16 con 8; muros = lado² / 8 (la misma densidad del 12,5 %). Puntos de salida, separación y conectividad no cambian. La versión de reglas pasa a `m1.1-2026-11-25`.
7. **Frase de objetivo y pistas de movimiento (2026-11-25).** Con TEV1-0.8B eligiendo «End turn» 27 de 28 veces y PPLX-DECIDER-FLASH-4B yendo y viniendo entre g7 y h7, se vio que los modelos no distinguen qué movimiento los acerca a un rival, porque la opción solo nombraba la casilla destino. Medido en vivo con 3 modelos: solo la frase de objetivo los hacía alejarse con más seguridad; la frase **más** una nota en cada movimiento («closer to KEV: 10 -> 9 steps», «away from…», «same distance to…») hizo que los 3 eligieran uno que acerca. Reglas: la ficha dice «GOAL: win the match in as few rounds as possible…», la cabecera pone «R{n} of {máx}», la pregunta de acción pide «the action that gets you closest to winning soon», «Terminar turno» muestra los PA sin usar y el rival de la pista es el más cercano **por camino** (pasos rodeando muros, empate al id menor). Las distancias de flecha, bola de fuego y la tabla RIVAL siguen siendo Manhattan. El texto en español del panel humano lleva la misma pista (misma función del núcleo).
8. **Mapas aún más grandes y salidas aleatorias (2026-11-25).** Lado 16 + máx(0, jugadores − 4) (de 16×16 a 20×20); la versión de reglas pasa a `m1.2-2026-11-25`; muros = lado² / 8. Las salidas son celdas aleatorias de todo el mapa, a distancia Manhattan ≥ 6 entre sí y sin muros a distancia Chebyshev ≤ 1; el suelo sigue conectado.

9. 2026-11-25, pedido del propietario: orden de turnos fijo durante toda la partida.

## 13. Lo que queda en manos del constructor
- Versión exacta de Unity 6 LTS, URP, UI Toolkit o uGUI, librería SQLite (p. ej. sqlite-net) y librería de animación por código.
- Valores de daño, alcances y equilibrio, siempre en configuración.
- Generadores de mapas y de puzzles (dentro de las reglas de §5).
- Atajos de teclado de los controles.
- Efectos de sonido CC0 sencillos (opcionales).
- Estructura de carpetas, nombres de clases y pruebas. Las reglas del núcleo llevan pruebas unitarias (EditMode) con el cliente falso y semillas fijas.

## 14. Riesgos
- **Los modelos juegan casi al azar** (lo visto con `tev1:0.8b`). Mitigación: el primer hito lo comprueba antes del arte.
- **Las cargas hacen lento el modo Directo.** Mitigación: grabar en Repetición, jugar en Lote y pocas rondas por nivel.
- **Disco**: tras el roster (unos 71 GB) y Unity (15–20 GB) quedan unos 25 GB libres. Mitigación: no descargar más modelos sin quitar otros.
- **Ruido en el ranking** por la suerte y los pactos. Mitigación: semillas, rotación del orden y muchas partidas.
- **Arte**: los packs gratuitos pueden no cubrir todas las animaciones (§10.5).
