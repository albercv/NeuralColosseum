# Sobrevivir y puntuar: premios, trampas y puntos ajustables — diseño

*2026-11-25. Pedido por el propietario tras probar la versión con menú: «el objetivo del juego debe ser sobrevivir para intentar obtener el mayor número de puntos posibles, matar al enemigo debe ser una estrategia más… No quiero que el juego se base solo en matar al rival que tengas más cerca», con trampas y premios al azar en el mapa. Lo marcado **[decisión mía]** no se consultó y se puede corregir. Sustituye, para esta versión, el objetivo de §5.2 del spec principal y adelanta parte de §5.5.*

## 1. Para qué
Que haya varias estrategias que compitan: aguantar vivo, ir a por premios, evitar o aprovechar trampas, y pelear cuando compense. Hoy el único camino a los puntos es el daño y las eliminaciones, y las pistas de movimiento empujan a todos hacia el rival más cercano.

**Éxito:** en partidas solo de modelos, no todos persiguen al rival más cercano; se ven luchadores que recogen premios, que esquivan trampas conocidas y que ganan por puntos sin haber eliminado a nadie.

**Anti-objetivos:** que esconderse en una esquina sea siempre lo mejor (por eso los premios aparecen por el mapa y obligan a moverse); que la ficha revele trampas que el modelo no conoce; que dos partidas con distintos puntos se comparen como si fueran iguales.

## 2. Puntos (aprobados por el propietario)
| Fuente | Valor inicial | Nombre en el modal |
|---|---|---|
| Cada ronda que acabas vivo | +10 | Ronda viva |
| Recoger un cristal | +50 | Cristal |
| Daño hecho | 1 por punto de vida | Daño (por punto de vida) |
| Eliminar a un rival | +50 | Eliminar a un rival |
| Ser el último en pie | +50 | Último en pie |

- «Ronda viva» se cobra al final de cada ronda por cada luchador vivo. La partida sigue terminando a las 15 rondas o cuando queda uno.
- **No van fijos en el código** (pedido): son ajustes de la partida (`RulesConfig`) con esos valores iniciales.
- **Modal «Puntos»** (pedido): en el menú, un botón «Puntos…» abre una ventana encima del menú con un campo numérico por fila de la tabla, y los botones «Restablecer» (vuelve a los valores iniciales), «Cancelar» y «Guardar». **[decisión mía]** Enteros de 0 a 1000; un valor no válido se marca en rojo y no deja guardar.
- **Se guardan en la base de datos SQLite** del juego (la misma `arena.db`) y se cargan al abrir el menú, así que los cambios se mantienen entre sesiones (pedido). **[decisión mía]** Tabla `settings` (clave, valor).
- **[decisión mía]** Cada partida guarda en la tabla `matches` los puntos con los que se jugó, para no mezclar al comparar. El comando `arena` usa los valores iniciales y también los guarda; `arena report` avisa si un lote mezcla valores distintos.

## 3. Premios (visibles para todos) **[decisión mía]**
- Se colocan al azar en casillas libres: al empezar, tantos como jugadores + 2; y después aparece uno nuevo al principio de cada ronda múltiplo de 3 (rondas 3, 6, 9, 12), hasta un máximo en el mapa igual al número de jugadores + 2.
- Se recogen al entrar en la casilla; desaparecen al recogerlos.
- Tipos y reparto al azar con la semilla:
  - **Cristal** (la mitad): suma los puntos de «Cristal».
  - **Poción** (una cuarta parte): +1 poción (máximo 2 en la mano).
  - **Energía** (una cuarta parte): +3 PA en tu siguiente turno.

## 4. Trampas (ocultas) **[decisión mía, del §5.5 del spec principal]**
- Número: casillas del mapa / 25 (10 en 16×16, 16 en 20×20), en casillas libres, nunca en una salida ni pegadas a ella.
- Tipos (a partes iguales):
  - **Pinchos:** −15 de vida.
  - **Veneno:** −5 de vida al final de cada ronda durante 3 rondas; curarse lo quita.
  - **Agotamiento:** 5 PA en vez de 10 durante tus 2 siguientes turnos.
- Salta al entrar en la casilla (también si te empujan a ella). Desde ese momento **todos la ven** y sigue activa: quien vuelva a pisarla vuelve a sufrirla.
- **Pistas:** cada trampa marca una casilla vecina libre con un indicio («suelo agrietado», «olor a azufre», «aire pesado»). La ficha muestra los indicios a 3 pasos o menos del luchador.
- **Acción nueva «Detectar trampas»** (3 PA): descubre las trampas a 2 casillas o menos, solo para quien la usa («Lo que sabe» en su ficha).
- Quien mira ve las trampas ocultas en tenue en el tablero; los modelos y el humano no las ven hasta descubrirlas (anti-objetivo).

## 5. Lo que leen los modelos
- **Objetivo** (sustituye a la frase actual, en inglés):
  `GOAL: have the most points when the match ends (after round {MaxRounds}, or when only one fighter is left). Points: +{RoundAlive} for every round you end alive, +{Crystal} per crystal you pick up, +{Damage} per hp of damage you deal, +{Kill} per rival you eliminate, +{LastStanding} for being the last one standing. Hidden traps hurt you; staying alive matters.`
- **Ficha**: líneas nuevas con los premios a la vista (los 5 más cercanos, con su casilla y pasos), las trampas conocidas (vistas saltar o detectadas, las 5 más cercanas), los indicios cercanos y los efectos activos (envenenado, agotado, energía).
- **Pistas en las opciones de moverse**: además del rival más cercano, el premio más cercano por pasos («closer to crystal at e5: 4 -> 3 steps») y un aviso si la casilla de destino es una trampa conocida («KNOWN TRAP: spikes»).
- Lo que se cobra por moverse a un premio o a una trampa no se le dice antes: solo lo que ya sabe.

## 6. En pantalla
- Premios y trampas con formas provisionales (la estética llega en su propio trabajo): cristal, frasco y rayo encima de la casilla; trampas ocultas en tenue, descubiertas en rojo; indicios con una marca pequeña.
- Avisos en el HUD al momento: «Flash recoge un cristal (+50)», «Tevo pisa pinchos (−15)», «Tevito detecta 2 trampas», «+10 por seguir vivo» al final de cada ronda.
- Panel del humano: botón fijo nuevo «Detectar» (tecla **V**).
- Tarjeta del luchador: efectos activos (veneno 2 rondas, agotado, +3 PA).

## 7. Fuera de esto
Los 5 niveles seguidos, la jaula, la niebla, la lava, la zona que se cierra, altares y puzzles, la diplomacia y los mensajes: siguen en el spec principal para más adelante. Los bots no cambian (el Cazador sigue cazando y el Azar sigue al azar), así que siguen siendo una referencia fija. La estética (KayKit) va en su propio diseño.

## 8. Cómo se comprueba
- Pruebas .NET: puntos por ronda viva, cristal, daño, eliminación y último en pie con valores distintos de los iniciales; colocación de premios y trampas (casillas libres, nunca en salidas, cantidades, aparición cada 3 rondas, tope); cada efecto de trampa y su duración; curarse quita el veneno; detectar solo para quien detecta; la ficha no muestra trampas no descubiertas; pistas de premio y aviso de trampa conocida; misma semilla → misma partida en .NET y Unity (nuevo EventHash); `settings` y los puntos de cada partida en SQLite.
- Pruebas EditMode: el modal valida, restablece, guarda y carga entre sesiones (base de datos de prueba); el botón «Detectar» y la tecla V.
- Partidas solo de modelos con la CLI (las 3 de siempre): cuántos premios recogen, trampas pisadas, cuántas veces persiguen al rival más cercano frente a ir a por premios, quién gana sin eliminar a nadie.
- Prueba del propietario en la app.

## 9. Decisiones tras la revisión del diseño **[decisiones mías; el propietario delegó: «tienes mi aprobación para todo»]**
1. **Las frases que empujan a perseguir se quitan.**
   - «Every AP you leave unused and every move that does not bring you closer to a rival is wasted» pasa a ser `Unused AP are lost at the end of your turn.`
   - La instrucción de la pregunta pasa a ser `Pick the action that earns you the most points over the whole match.`
   - Se quedan «End turn (N AP left unused)», que es un dato, y las pistas de movimiento hacia el rival y hacia el premio más cercanos.
   - Se mide con partidas solo de modelos (punto 4). Si hace falta, se ajusta la redacción hasta 2 veces.
2. **Con un humano sentado, el tablero muestra solo lo que sabe el humano:**
   - las trampas que vio saltar o que detectó;
   - los indicios a 3 pasos o menos de su luchador, como en la ficha.

   En una partida solo de modelos, quien mira ve todas las trampas en tenue. Las que ha detectado algún modelo llevan una marca pequeña con el color de ese asiento. Las que han saltado se ven en rojo para todos.
3. **Empujar a un rival sobre una trampa cuenta para quien empuja:** el daño, el veneno y la posible eliminación, igual que la quemadura de la bola de fuego.
   - La opción de empujar avisa si la casilla de llegada es una trampa conocida (`lands on c4 - KNOWN TRAP: spikes`).
   - Solo cuenta la casilla donde acaba el empujón; las casillas por las que pasa no hacen saltar trampas.
4. **Medida de éxito.** Se juegan 6 partidas solo de modelos (los 3 de siempre, con las semillas rotando). Pasa si se cumplen las dos cosas:
   - de media, cada modelo recoge al menos 1 premio por partida;
   - menos del 70 % de los movimientos son «closer to» el rival más cercano.

   Si no pasa, se ajusta la redacción (punto 1) hasta 2 veces. Después se informa con los números, se cumpla o no.
5. **La puerta PASA / NO PASA del hito 1** solo se calcula para las reglas `m1*`. Con las reglas nuevas, `arena report` dice «sin veredicto: el umbral es del hito 1». Se recalibrará más adelante.
6. **Orden:** este trabajo empieza cuando la tanda rápida esté junta en `feat/tanda-rapida`, porque el botón «Detectar» va en el panel fijo y la tecla V no puede chocar con las letras de opción. Las formas provisionales de premios y trampas van en un archivo propio de la vista, sin tocar los personajes, para no chocar con la estética que se hace en paralelo.
