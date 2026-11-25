# Cofre con llave, puntos al final, rondas configurables y estrategia visible — diseño

*2026-11-25. Pedido por el propietario. Lo marcado **[decisión mía]** no se consultó (el propietario delegó: «tienes mi aprobación para todo») y se puede corregir. Reglas resultantes: `m3`.*

## 1. Puntos por sobrevivir solo al final (pedido)
- Se quita «+10 por cada ronda viva». Al acabar la partida (ronda máxima o queda uno), **cada luchador vivo recibe +50** («Seguir vivo al final»). El «último en pie» (+50) se mantiene.
- En el modal «Puntos…», «Ronda viva» pasa a «Seguir vivo al final» (50). Clave de ajustes `points.surviveEnd`. Se añade «Cofre: tesoro» (150, clave `points.chestTreasure`).
- Texto del objetivo para los modelos: `GOAL: have the most points when the match ends (after round {MaxRounds}, or when only one fighter is left). Points: +{SurviveEndPoints} if you are alive at the end, +{CrystalPoints} per crystal, +{PointsPerDamage} per hp of damage you deal, +{KillPoints} per rival you eliminate, +{LastStandingPoints} for being the last one standing, +{ChestTreasurePoints} for opening a treasure chest. Hidden traps hurt you; staying alive matters.`

## 2. Rondas configurables (pedido: «límite de turnos configurable en la escena principal»)
- Campo «Rondas» en el menú de la partida (junto a Jugadores y Semilla), de 5 a 50, por defecto 15, guardado en SQLite (`match.maxRounds`) y usado como `RulesConfig.MaxRounds`. **[decisión mía]** Las partidas automáticas (`-arenaRoster`) usan 15 salvo `-arenaRounds N`.

## 3. Cofre especial con llave (pedido)
- **Cuándo [decisión mía]:** al empezar una ronda elegida al azar entre `min(10, ⌈2·MaxRounds/3⌉)` y `max(esa, MaxRounds − 2)`; con 15 rondas, entre la 10 y la 13. Un cofre por partida.
- **Dónde:** el cofre ocupa una casilla libre al azar (bloquea el paso, como un muro); la llave aparece en otra casilla libre a 6 pasos o más del cofre. Nunca sobre trampas, premios o luchadores.
- **Público:** todos lo ven, se anuncia en pantalla («¡Ha aparecido un cofre! Contiene: Arma legendaria. La llave está en f9») y en la ficha de los modelos.
- **Llave:** se recoge pisándola. Quien la lleva se ve en pantalla y en la ficha de todos («KEY: carried by Flash»). Si quien la lleva es eliminado, la llave cae en su casilla.
- **Abrir:** acción nueva «Abrir cofre» (2 PA), solo con la llave y en una casilla vecina al cofre. Al abrirlo desaparecen cofre y llave.
- **Contenido [decisión mía]:** se sortea al aparecer, y se anuncia, uno de:
  - **Tesoro:** +150 puntos (configurable).
  - **Arma legendaria:** el resto de la partida tus golpes, golpes pesados, empujones y flechas hacen el doble de daño.
  - **Elixir:** vida al máximo y +2 pociones.
- **Modelos:** la ficha añade `CHEST at k12 (contains: legendary weapon) · KEY at f9` o `KEY: carried by Flash`; las opciones de moverse dicen también si te acercas a la llave o al cofre (si llevas la llave); `Open chest (2 AP): legendary weapon` cuando es legal. Las reglas explican el cofre en una línea.
- **Humano:** botón fijo «Abrir cofre» (tecla O) en el panel; textos en español.
- **Pantalla:** cofre `chest_gold` y llave `key` de KayKit; la llave flota sobre quien la lleva.

## 4. Estrategia visible (pedido: «saber qué estrategia sigue cada jugador, un mensaje que explique por qué hace los movimientos»)
Estos modelos de decisión **no escriben texto**: eligen una opción y dan probabilidades. Por eso **[decisión mía]** la explicación se construye de dos fuentes honestas:
1. **Por qué de cada acción (sin coste extra):** con la opción elegida y lo que el juego calculó para ella (se acerca a…, daño, puntos, peligro) se escribe una frase en la tarjeta: «Se mueve a e5: se acerca al cristal (4 → 3) y ningún rival le alcanza allí · seguridad 71 %».
2. **Estrategia global, declarada por el propio modelo** (pedido: «estrategia global… pasar desapercibido y moverme por mi zona buscando tesoros, o matarlos a todos, o conseguir las mejores armas, o aliarme con todos los que pueda»): al empezar la partida, y otra vez cada 5 rondas **[decisión mía]**, se le hace una pregunta más en la misma petición: «¿Cuál es tu estrategia para esta partida?» con opciones fijas:
   - **Sigilo:** pasar desapercibido, quedarme en mi zona y buscar tesoros.
   - **Exterminio:** eliminar a todos.
   - **Armamento:** conseguir las mejores armas y el cofre.
   - **Diplomacia:** aliarme con todos los que pueda (cuando existan las alianzas, §7).
   - **Supervivencia:** evitar peleas y llegar vivo al final.
   - **Oportunista:** atacar al más débil cuando convenga.
   En pantalla: la estrategia de cada jugador en el marcador (icono + palabra) y en su tarjeta («Estrategia: Sigilo (64 %)»), con un aviso cuando la cambia («Flash cambia a Exterminio»). Su estrategia vigente entra en su ficha como memoria («YOUR STRATEGY: stealth — stay in your area, look for treasures»). Los bots declaran una fija (Azar: Oportunista al azar; Cazador: Exterminio).
- Resumen de partida **[decisión mía]**: en la tarjeta, reparto de sus acciones por intención («premios 55 % · ataque 30 % · huida 15 %»).

## 7. Alianzas (anotado para después, pedido del propietario)
- Se puede **pagar con puntos** para proponer una alianza.
- Una alianza se puede **aceptar o rechazar**.
- Una alianza se puede **respetar o romper** (traición).
Se diseñará junto con la diplomacia del spec principal (§5.7).

## 5. Fuera de esto
Más de un cofre por partida, cofres trampa, robar la llave sin matar. Elegir clase de luchador.

## 6. Cómo se comprueba
Pruebas .NET de: puntos al final (y no por ronda), rondas configurables, aparición del cofre en el rango, llave (recoger, caer al morir), abrir (legalidad, contenido, efectos de cada premio), textos de ficha y opciones, EventHash nuevo. EditMode: campo Rondas y modal guardados, panel «Abrir cofre», explicación «por qué», plan mostrado. Partidas solo de modelos (6) con los modelos pequeños (nunca el 27B): cuántas veces van a por el cofre, quién lo abre, planes declarados frente a acciones.
