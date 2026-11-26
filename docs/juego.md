# Arena de Decisión: cómo funciona el juego

Estado: versión del 26-11-2026 con pactos, alianzas e ira. Los valores son los de serie; los puntos y las rondas se pueden cambiar en el menú.

## 1. Qué es

Un combate por turnos, todos contra todos, en una mazmorra vista desde arriba. Juegan de 2 a 8 luchadores. A cada uno lo controla un «cerebro»:

| Asiento | Quién decide |
|---|---|
| **Tú (humano)** | Tú, con el teclado o los botones. |
| **Modelo IA** | Un modelo local de Ollama. Recibe una ficha con las reglas, la situación y las opciones, y reparte probabilidades entre ellas. Se juega la que elige. |
| **Bot aleatorio** («Azar») | Elige cualquier opción legal al azar. |
| **Bot cazador** («Cazador») | Va a por el rival con menos vida: le pega si lo tiene al lado (golpe pesado si puede), si no se acerca, y si no puede, termina el turno. |

Sirve para dos cosas: ver cómo deciden los modelos pequeños (qué opción eligen, con qué seguridad y por qué) y jugar contra ellos.

**Todos los luchadores son iguales**: misma vida inicial, mismos puntos de acción y mismas acciones de combate. El personaje es solo aspecto.

## 2. La partida

### Tablero
- Cuadrícula de 16×16 casillas, una más por lado por cada jugador por encima de 4 (8 jugadores: 20×20). Columnas con letras (a, b, c…) y filas con números.
- Un octavo de las casillas son paredes. El suelo siempre queda conectado.
- Los luchadores empiezan separados al menos 6 casillas entre sí.
- Las distancias se cuentan en línea recta por casillas (sin diagonales). Los «pasos» son el camino real andando, rodeando paredes.
- Todo sale de una **semilla**: con la misma semilla y los mismos jugadores, el mapa, las trampas y los premios son idénticos.

### Rondas y turnos
- La partida dura **15 rondas** (de 5 a 50, se elige en el menú) o hasta que solo queda uno vivo.
- En cada ronda juega cada luchador vivo una vez. El **orden de turnos se sortea al empezar y es fijo toda la partida**; el marcador lo enseña con «1º», «2º»…
- Cada turno tienes **10 PA** (puntos de acción). Los que no gastes se pierden.
- Al empezar tu turno: se te quita la defensa, recibes los PA (5 si estás agotado, +3 si cogiste energía) y, si estás ardiendo, te quema.
- Al acabar la ronda: el veneno hace su daño.
- Un modelo tiene 60 s para pensar cada decisión, solo contra cuelgues. Si se pasa o responde mal, su turno acaba y se apunta como fallo.

## 3. Acciones

| Acción | Coste | Efecto |
|---|---|---|
| **Mover** | 1 PA | Una casilla arriba, abajo, izquierda o derecha. No se puede entrar en paredes, otros luchadores ni el cofre. |
| **Golpe** | 2 PA | 12 de daño a un rival pegado a ti. |
| **Golpe pesado** | 4 PA | 22 de daño a un rival pegado a ti. **Atraviesa la defensa.** |
| **Flecha** | 3 PA | 9 de daño a un rival a distancia de 2 a 5. Las paredes la bloquean. |
| **Bola de fuego** | 5 PA | Apuntada a un rival a 3 casillas o menos. Daña 14 a **todos** los del cuadrado 3×3 alrededor del objetivo, **tú incluido** si estás dentro, y los deja **ardiendo**: 5 de daño al empezar sus 2 turnos siguientes. Después tarda 3 rondas en estar lista otra vez. |
| **Empujón** | 2 PA | 4 de daño a un rival pegado a ti y lo desplaza 2 casillas. Se para en paredes, luchadores y el borde. Si cae en una trampa, la activa (los puntos del daño de los pinchos son tuyos); si cae en un premio o en la llave, los coge. |
| **Defenderse** | 3 PA | Hasta tu próximo turno recibes la mitad de daño, salvo del golpe pesado (y de quemaduras, veneno y trampas). |
| **Curarse** | 3 PA | +25 de vida, gasta una poción y cura el veneno. Empiezas con 1 poción; máximo 2. |
| **Detectar trampas** | 3 PA | Descubre las trampas a 2 casillas o menos. Solo las ves tú. |
| **Abrir cofre** | 2 PA | Con la llave encima y pegado al cofre (arriba, abajo, izquierda o derecha; en diagonal no vale). |
| **Terminar turno** | 0 | Pasa el turno. |

La vida máxima es 100. El daño nunca baja de 0 ni te deja por debajo de 0 de vida.

## 4. Objetos

### Premios (se cogen al pisarlos)
| Premio | Efecto | Probabilidad |
|---|---|---|
| **Cristal** | +50 puntos | 1/2 |
| **Poción** | +1 poción (máximo 2) | 1/4 |
| **Energía** | +3 PA en tu próximo turno | 1/4 |

Al empezar hay tantos premios como jugadores más 2. Cada 3 rondas aparece uno nuevo, si hay menos de ese número y no es la última ronda.

### Trampas (ocultas)
Hay una trampa por cada 25 casillas (10 en un tablero de 16×16), repartidas a partes iguales entre los tres tipos. Se activan **cada vez** que alguien las pisa:

| Trampa | Efecto | Indicio |
|---|---|---|
| **Pinchos** | −15 de vida | grieta |
| **Veneno** | −5 de vida al final de cada ronda durante 3 rondas (curarse lo quita) | humo verde |
| **Agotamiento** | Solo 5 PA en tus 2 turnos siguientes | remolino |

Cada trampa tiene un **indicio** en una casilla pegada a ella (arriba, abajo, izquierda o derecha). Una trampa pisada queda a la vista de todos.

Qué se ve en pantalla:
- **Como espectador** ves todas las trampas.
- **Si juegas tú**, ves solo las que has detectado o se han pisado, y los indicios a 3 pasos o menos de ti. La leyenda de abajo a la izquierda explica cada indicio.

### El cofre y la llave
- Aparece **un cofre** en mitad de la partida: en una ronda al azar entre, más o menos, los dos tercios de la partida y dos rondas antes del final (con 15 rondas, entre la 10 y la 13). Se anuncia con su contenido y dónde está la llave.
- El cofre bloquea el paso como una pared, pero no las flechas.
- La **llave** aparece a 6 pasos o más del cofre. Se coge pisándola. Si su portador muere, la llave cae en su casilla.
- Con la llave, pegado al cofre: **Abrir cofre** (2 PA). Contiene una de estas tres cosas, al azar:
  - **Tesoro**: +150 puntos.
  - **Arma legendaria**: daño doble en golpe, golpe pesado, empujón y flecha (no en bola de fuego, quemaduras ni trampas) para el resto de la partida.
  - **Elixir**: vida al máximo y pociones al máximo.
- Mientras el cofre está en el tablero, abajo a la izquierda se ve «Cofre: … · llave en f9», «la lleva X» o «la llevas tú».

## 5. Puntuación

| Cómo | Puntos (de serie) |
|---|---|
| Por cada punto de vida de daño que haces a un rival | +1 |
| Por eliminar a un rival | +50 |
| Por cada cristal | +50 |
| Por abrir un cofre con tesoro | +150 |
| Por seguir vivo al final de la partida | +50 (a todos los vivos) |
| Por ser el último en pie | +50 |

- El daño que te haces a ti mismo (tu propia bola de fuego) o el de las trampas que pisas no da puntos a nadie.
- **Gana quien siga vivo al acabar y tenga más puntos entre los supervivientes.** Si hay empate en cabeza entre los supervivientes, comparten la victoria.
- La clasificación sitúa a los supervivientes por delante de los eliminados. Cada grupo se ordena por puntos y los empates comparten puesto. Si todos quedan eliminados, nadie gana y la clasificación empieza en el puesto 2, reservando el puesto 1 para quienes ganan.
- El cartel final indica quién gana o si todos quedaron eliminados. Si hay una bonificación por sobrevivir, muestra el importe («por seguir vivo» si eres tú).
- En el menú, «Puntos…» deja cambiar nueve valores: seguir vivo al final, cristal, daño, eliminar, último en pie, cofre (tesoro), pacto por ronda, alianza contra el líder e incumplir la alianza. Se guardan para las siguientes partidas.
- «Los modelos conocen los puntos» está en Sí de serie. En No, los modelos conocen el objetivo de sobrevivir y quedar primeros entre los vivos. Sus textos ocultan la puntuación y los importes, incluidos los costes y las penalizaciones de diplomacia. El ajuste se guarda al empezar y se registra con la partida como `modelsKnowPoints=0` o `modelsKnowPoints=1`. Los textos del jugador humano muestran los valores en ambos casos.

### Pactos, alianzas e ira

- Solo los modelos de Ollama pueden proponer, con un máximo de una propuesta saliente pendiente por luchador. Eligen a quién proponérselo y después qué ofrecer. El destinatario debe estar vivo y no tener ya un acuerdo activo con el proponente. El asiento humano queda fuera de la diplomacia.
- **Pacto de no agresión** de 1, 2 o 3 rondas. Cuesta **25 puntos por ronda** (25, 50 o 75). **Alianza contra el líder** de 1 ronda. Cuesta **50 puntos** y solo la pueden formar dos luchadores que no sean el líder. El líder es el único luchador vivo con más puntos que todos los demás, si tiene más de cero. El objetivo se fija cuando se hace la propuesta.
- El proponente paga al enviar la oferta. Solo se ofrecen opciones que pueda pagar y el coste nunca se devuelve. El destinatario acepta o rechaza al empezar su siguiente turno. Azar acepta y Cazador rechaza. Si muere uno de los dos, o muere el objetivo de la alianza antes de la respuesta, la propuesta caduca.
- Si se acepta en la ronda R, el acuerdo dura hasta el final de la ronda R más su duración. Cada aliado tiene que causar daño al líder señalado al menos una vez durante el acuerdo. Si ambos cumplen, no hay ajuste de puntos. Si uno incumple, da hasta **100 puntos** al otro. Si ambos incumplen, cada uno pierde hasta **100 puntos**. Cada pérdida se limita a lo que tiene quien paga. Si muere un aliado o muere el objetivo antes del vencimiento, la alianza termina sin ajuste.
- Un golpe, golpe pesado, flecha, empujón o bola de fuego que dañe al otro firmante rompe el acuerdo y se registra como **traición**. Cuenta el daño de área. Los daños posteriores por quemadura o veneno no rompen acuerdos. La víctima entra en **ira** contra quien la traicionó durante sus siguientes **3 turnos**. Solo puede atacarlo o moverse acortando el camino hacia él. Si no puede hacer ninguna de esas cosas, solo puede terminar el turno. La ira acaba antes si muere el traidor.

## 6. Personajes

Modelos 3D de KayKit, solo de aspecto:

| Personaje | Lleva |
|---|---|
| Knight (caballero) | espada y escudo; **siempre para el humano** |
| Barbarian (bárbaro) | hacha |
| Mage (mago) | bastón |
| Rogue (pícaro) | daga |
| Rogue_Hooded (pícaro encapuchado) | daga |
| Skeleton_Warrior (esqueleto guerrero) | hoja y escudo |
| Skeleton_Mage (esqueleto mago) | bastón |
| Skeleton_Rogue (esqueleto pícaro) | hacha |

En el menú, cada asiento elige su personaje con el selector a la derecha (retrato y ◀ ▶). Si eliges uno que ya tiene otro asiento, se intercambian. Por defecto el humano lleva el Knight y los demás van en orden. Las partidas lanzadas con `-arenaRoster` usan siempre ese orden. Al atacar cambian de arma según la acción: arco para la flecha, bastón para la bola de fuego, espadón para el golpe pesado. Los modelos de IA llevan un apodo en pantalla («Flash»…), y debajo se ve el modelo real.

## 7. Cómo se juega

### Menú
Cada asiento es una tarjeta con su color, el tipo, el modelo de IA (si lo es) y el personaje. El panel de ajustes reúne jugadores, rondas, semilla, «Puntos…», «Los modelos conocen los puntos» y sonido. Abajo están «Empezar» y «Salir» (cierra el programa).

### Pantalla de la partida
- **Arriba**: la ronda («Ronda 3/15»), los controles de reproducción, «Abandonar» y el marcador, con el orden de turno, el color, la vida, los puntos y la estrategia declarada de cada luchador que tenga una. Pasa el cursor por la estrategia para leer cómo busca sumar puntos. Debajo aparecen sus pactos y alianzas vigentes, propuestas pendientes e ira. Pasa el cursor por esa línea para leer la situación completa. El rombo ◆ marca a quien haya traicionado durante la partida.
- **En el tablero**:
  - En la vista general, desplaza dos dedos en vertical en el trackpad del Mac o gira la rueda del ratón sobre el tablero para acercar o alejar la vista alrededor del cursor (de 1× a 4×). Con la vista ampliada, mantén pulsado el botón principal y arrastra para mover el tablero.
  - Haz doble clic sobre el tablero o pulsa **0** con el cursor sobre él para recuperar el encuadre. «Revancha», una partida nueva y volver al menú restablecen el zoom.
  - El luchador en turno lleva un halo blanco-cian.
  - Si además va ganando (la mayor puntuación entre los vivos y más de 0 puntos), el halo es dorado. Si hay empate en cabeza, cada líder recibe el halo dorado en su turno.
  - Cuando no es su turno, el que va ganando conserva una pequeña corona dorada junto a su nombre.
- **Abajo a la izquierda**: la ficha del luchador activo, con su vida, sus PA, el tiempo pensando, su estrategia con la probabilidad elegida («Estrategia: Sigilo (64 %)»), una descripción breve debajo y sus estados («Lleva la llave», «Veneno 2 rondas», «Agotado»…). La ficha también detalla los acuerdos, las propuestas pendientes y la ira del luchador. Al retroceder en la reproducción ves la estrategia que tenía en ese momento.
- **Abajo a la derecha**:
  - las 3 opciones más probables de su última decisión, con su porcentaje;
  - «Por qué», una frase sobre lo que ha hecho;
  - «Juego», cómo reparte sus decisiones (ataque, acercamiento, premios, espera…).
- **Arriba a la izquierda**: avisos de lo que pasa («Flash coge un cristal», «Flash cambia a Exterminio»…). Los avisos muestran quién propone a quién, qué se ofrece, cuánto cuesta, si se acepta, rechaza o caduca, las traiciones, la salida de la ira y la liquidación de las alianzas.
- **Al acabar** sale la pantalla de estadísticas:
  - una tabla por jugador, ordenada por puesto: puntos con su desglose (daño, eliminaciones, cristales, cofre, supervivencia), daño hecho y recibido, eliminaciones, premios, trampas pisadas, cofre, estado (vivo o en qué ronda y por quién fue eliminado), decisiones, fallos, tiempo medio por decisión y seguridad media;
  - junto al desglose de puntos, la estrategia inicial y sus cambios con la ronda («Sigilo → Exterminio (R6)»);
  - las propuestas enviadas, cuántas fueron aceptadas y las traiciones (◆). El desglose y el gráfico de puntos por ronda incluyen los costes y ajustes de diplomacia;
  - los botones «Revancha» (mismos jugadores), «Menú» y «Ver tablero».

### Si juegas tú
En tu turno sale un panel con botones; cada uno dice su coste y su resultado (daño, vida que queda, riesgo, trampa conocida…). Las teclas son:

| Tecla | Acción |
|---|---|
| Flechas | mover |
| G / P | golpe / golpe pesado |
| E | empujón |
| F | flecha |
| B | bola de fuego |
| D | defenderse |
| C | curarse |
| V | detectar trampas |
| O | abrir cofre |
| T | terminar turno |
| 1–9 | elegir objetivo |
| M | silenciar o activar el sonido |

### Reproducción
Funciona también en directo, con las IAs jugando.

| Botón | Tecla | Qué hace |
|---|---|---|
| ⏮ / ⏭ | Mayús+J / Mayús+L | Ronda anterior / siguiente |
| ◀ / ▶ | J / L | Acción anterior / siguiente |
| ⏯ | K | Pausar / seguir |
| − / + | − / + | Velocidad, de x0,25 a x8 |
| Directo | — | Vuelve al momento actual |

La pausa solo para lo que ves: los modelos siguen pensando y sus jugadas esperan en cola. Un botón que no se puede usar en ese momento sale apagado. Al retroceder ves la estrategia, las propuestas, los acuerdos, la ira y las marcas de traición tal y como estaban en ese momento. Si juegas tú, al volver atrás se oculta tu panel y reaparece al volver al directo.

### Sonido
Hay música de menú y de partida, una sintonía de victoria y efectos para cada acción. En el menú, la fila «Sonido» tiene Música, Efectos y Silenciar; se guarda.

## 8. Cómo deciden los modelos

En cada decisión el modelo recibe:
- las reglas;
- su estado (vida, PA, pociones, efectos);
- los premios cercanos y el cofre con su llave;
- una tabla de rivales (distancia, daño hecho y recibido);
- lo último que ha pasado, sus propuestas pendientes, acuerdos vigentes, acuerdos públicos entre rivales, todas las traiciones y su ira o la de quienes van a por él;
- la lista de opciones con su resultado ya calculado: daño, si elimina, cuántos rivales podrán atacarle, si se acerca a la llave, si daña a un aliado y rompe un acuerdo, o si daña al objetivo de su alianza…

Responde con una probabilidad para cada opción y se juega la elegida. Si hay muchas opciones, decide en dos pasos: primero el tipo de acción y después el objetivo o la dirección.

En la primera petición del turno, junto a la acción, hay una pregunta por propuesta recibida y, si puede pagar una, una pregunta que le permite proponer a un rival o elegir «nobody». Si elige a un rival, la siguiente petición le pregunta qué ofrece. La ficha y las preguntas indican la fecha de vencimiento, el objetivo, las penalizaciones y si ya ha dañado al objetivo de su alianza.

En su primera decisión de las rondas 1, 6, 11, 16 y cada cinco a partir de ahí, el modelo recibe también «Which strategy gives you the best chance to finish alive with the most points? If you already have a strategy, you may keep it or change it.». Si ese turno termina sin respuesta, la pregunta pasa a su siguiente decisión. Las opciones, en orden fijo, son Sigilo, Exterminio, Armamento, Diplomacia, Supervivencia y Oportunista. Diplomacia consiste en hacer pactos de no agresión y puntuar con los premios mientras los rivales se pelean.

La ficha recuerda la estrategia vigente en una línea, por ejemplo `YOUR STRATEGY: stealth — stay away from rivals and score from prizes and the chest`. Azar declara Oportunista y Cazador declara Exterminio. El asiento humano queda sin declaración. El informe de la CLI muestra las proporciones de estrategia por modelo y los recuentos de propuestas, aceptaciones, rechazos, traiciones e iras sufridas.

## 9. Para lanzar partidas

- App: `unity/Build/ArenaDecision.app`.
- Partida automática:

  ```
  open -n unity/Build/ArenaDecision.app --args -arenaRoster "ollama:tev1:4b-nvfp4,random,simple" -arenaSeed 1
  ```

  Opciones:
  - `-arenaRounds N`: rondas.
  - `-arenaUseSavedPoints`: usa los puntos guardados en «Puntos…».
  - `-arenaScreenshots carpeta`: guarda capturas.
  - `-arenaQuitAtEnd`: cierra la app al acabar.
  - `-arenaMute`: sin sonido.
  - `-arenaSpeed N`: velocidad inicial (0,25; 0,5; 1; 2; 4; 8).
  - `-arenaDb`: otra base de datos.
  - `-arenaOllama`: otra dirección de Ollama.
- Partidas sin pantalla y medición de modelos: la CLI de .NET (`dotnet run --project dotnet/Cli`); está en el README.

## 10. En camino

**Aprobado, sin empezar:**
- Repetición de partidas guardadas, barra de tiempo con marcas y «siguiente evento».
- Medición de los modelos pequeños con el cofre.
