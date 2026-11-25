# Menú de partida y jugador humano — diseño

*2026-11-24. Pedido por el propietario tras cerrar el hito 1: «necesitamos un menú para lanzar las partidas, poner número de jugadores y elegir si yo quiero jugar en lugar de una IA». Trabajo en autónomo: las decisiones marcadas **[decisión mía]** no se consultaron.*

Cambia un no-objetivo del spec principal (`2026-11-24-arena-decision-design.md` §2, «jugadores humanos»): ahora **un** humano puede ocupar un asiento.

## Qué se construye
1. **Menú al abrir la app** (en español, UI Toolkit, mismo estilo oscuro que el HUD):
   - **Jugadores**: de 2 a 8 (botones − / +). Por defecto 3.
   - **Una fila por asiento** con el tipo: «Tú (humano)», «Modelo IA», «Bot aleatorio» o «Bot sencillo». Con «Modelo IA» aparece un desplegable con los **modelos de decisión instalados en Ollama** (se leen al abrir el menú; si Ollama no responde, se avisa y esa opción se desactiva).
   - **Solo un «Tú»** **[decisión mía]**: elegir «Tú» en un asiento cambia cualquier otro «Tú» a «Bot sencillo».
   - **Semilla**: campo numérico y botón 🎲 para una al azar.
   - **Empezar partida**: comprueba antes que cada modelo elegido carga (como la precarga del comando `arena`); si alguno falla, el error sale en el menú y no empieza.
   - Por defecto **[decisión mía]**: asiento 1 «Tú», asiento 2 el primer modelo de decisión encontrado (si hay `tev1:4b-nvfp4`, ese), asiento 3 «Bot sencillo».
2. **Durante la partida**: botón «Abandonar» (vuelve al menú). Al acabar: «Revancha» (mismos asientos, semilla + 1) y «Menú».
3. **Jugador humano**: cuando le toca, el HUD muestra «Tu turno — elige una acción» y un botón por opción legal, con su letra y el texto en español (el mismo traductor que usan las barras de probabilidad). También vale pulsar la letra en el teclado. Las preguntas en dos pasos funcionan igual (llegan dos peticiones). La decisión se guarda en SQLite como la de cualquier cerebro (probabilidad 1 para la elegida).
4. **Marcador para hasta 8 jugadores**: con más de 4, celdas compactas en dos filas; la cámara encuadra el mapa hasta 16×16 (con 8 jugadores).
5. **Sin menú cuando hay argumentos**: si se pasa `-arenaRoster`, la app arranca la partida directamente como ahora (automatización y capturas). El roster acepta la entrada nueva `human`.

## Decisiones
- **[decisión mía] Límite por turno con humano**: si hay un humano en la partida, el límite por turno sube a 30 min (sigue siendo solo contra cuelgues; nadie quiere que le corten su turno a los 5 min). Sin humano, 300 s como hasta ahora.
- **[decisión mía]** Nombre del humano en pantalla y en la base de datos: `TÚ`.
- **[decisión mía]** Lista de modelos: `GET /api/tags` y, para cada uno, `POST /api/show`; solo los que declaran la capacidad `decision`.
- Fuera de esto: varios humanos en el mismo Mac, elegir acciones pinchando en el tablero, reloj visible para el humano.

## Cómo se comprueba
- Pruebas .NET para la lista de modelos (con un servidor falso y una prueba real marcada como «live»).
- Pruebas EditMode de Unity para el cerebro humano (espera, elige, se cancela) y para pasar la configuración del menú a un roster (regla de un solo humano, nombres repetidos).
- Prueba manual de la app compilada: abrir el menú, montar una partida con «Tú» + un modelo + un bot, jugar varios turnos con botones y teclado, revancha y vuelta al menú; y una partida de 8 bots para el marcador y la cámara. Con capturas en `docs/notes/menu/`.
