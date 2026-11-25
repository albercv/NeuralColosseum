# Tanda rápida tras la prueba del propietario — diseño corto

*2026-11-25. Pedido por el propietario después de probar el menú y el asiento humano. Lo marcado **[decisión mía]** no se consultó; el propietario puede corregirlo.*

## Para qué
El propietario quiere un mapa con más espacio, salidas que no sean siempre las mismas, nombres de jugador con más personalidad y, cuando juega él, encontrar cada acción siempre en el mismo sitio con direcciones que entienda («arriba», no «norte»). Esto es una tanda pequeña; el cambio de objetivo (sobrevivir y sumar puntos), los premios y las trampas van en el diseño del hito 2, y la estética en el suyo.

## Qué se construye
1. **Mapa más grande:** 16×16 con 2–4 jugadores; +1 casilla de lado por cada jugador por encima de 4 (hasta 20×20 con 8). Muros: el 12,5 % de las casillas, como ahora.
2. **Salidas al azar** (pedido): cada luchador empieza en una casilla libre al azar de todo el mapa, no en el borde. **[decisión mía]** Distancia mínima de 6 casillas (Manhattan) entre dos salidas y sin muros alrededor de cada salida (como ahora). La justicia se mide en muchas partidas con semillas distintas (spec principal §7.3).
3. **Apodos** (pedido): en pantalla cada modelo lleva un apodo sacado de su nombre; la ficha de la partida (tarjeta inferior) muestra también el modelo exacto (`tev1:4b-nvfp4`).
   - **[decisión mía]** Apodos: `pplx-decider-flash` → **Flash**, `pplx-decider` → **Pplex**, `tev1:4b` → **Tevo**, `tev1:0.8b` → **Tevito**, `nimble-v3` → **Nimble**. Un modelo desconocido toma la primera palabra de su nombre con mayúscula inicial. Si dos asientos tienen el mismo apodo: «Flash» y «Flash 2».
   - **[decisión mía]** Solo cambia lo que se ve en Unity (marcador, carteles, tarjeta, mensajes). Lo que lee el modelo, la base de datos y el comando `arena` siguen con el nombre actual (`TEV1-4B`), para no romper el ranking ni la comparación entre partidas.
   - Los bots: «Bot aleatorio» → apodo **Azar**; «Bot sencillo» pasa a llamarse **«Bot cazador»** en el menú, con apodo **Cazador**, porque el nombre «sencillo» no decía qué hace (el propietario preguntó dos veces). El humano sigue siendo **TÚ**.
4. **Direcciones en español:** en toda la interfaz, «Mover arriba / abajo / izquierda / derecha» en lugar de norte / sur / oeste / este (arriba = norte del tablero). Lo que lee el modelo sigue en inglés con north/south.
5. **Panel del humano con sitio fijo** (pedido):
   - Una cruceta ↑ ↓ ← → para moverse y una fila fija de botones: Golpe, Golpe pesado, Empujón, Flecha, Bola de fuego, Defenderse, Curarse, Terminar turno. Cada botón está siempre en el mismo sitio; si esa acción no se puede hacer ahora, se ve desactivado.
   - Si la acción tiene varios objetivos (p. ej. Flecha a KEV o a FLASH), al pulsarla aparecen los objetivos debajo para elegir uno.
   - Cada flecha de la cruceta enseña la pista de distancia («te acercas a Flash: 10 → 9»).
   - Teclado **[decisión mía]**: flechas del teclado para moverse; letras fijas para el resto (G golpe, P golpe pesado, E empujón, F flecha, B bola de fuego, D defenderse, C curarse, T terminar turno); números 1–7 para elegir objetivo.
   - Las IAs siguen recibiendo las opciones barajadas a propósito (se dejan influir por el orden); solo el panel del humano usa sitios fijos.
6. **Cámara de jugador** (pedido: «cámara de jugador cuando te toca moverte, el resto del tiempo en rombo»):
   - Mientras es el turno del humano, la cámara pasa con una transición suave (≈0,6 s) a una vista con el norte arriba en pantalla, centrada en su luchador, inclinada y más cerca, de modo que ↑ en la cruceta es arriba en pantalla.
   - Al terminar su turno vuelve a la vista en rombo de siempre.
   - **[decisión mía]** Se ven al menos 7 casillas alrededor del luchador, y el tablero queda a la izquierda del panel.

## Fuera de esto
Cambio de objetivo y reparto de puntos, premios, trampas, personajes y animaciones (siguientes diseños). Volver a pasar la prueba de modelos del hito 1 (se hará tras el hito 2).

## Cómo se comprueba
- Pruebas .NET: tamaños 16/20, número de muros, salidas al azar con distancia mínima y mapa conectado para 2–8 jugadores en muchas semillas; EventHash re-fijado en .NET y Unity.
- Pruebas EditMode: apodos (tabla, desconocido, repetidos, bots, humano); textos «arriba/abajo…»; el panel fijo habilita y deshabilita según las opciones legales y envía la letra correcta (también en dos pasos); teclas.
- Prueba del propietario con la app: partida con «Tú» (cruceta, botones, cámara de jugador y vuelta al rombo) y partida de 8 bots.
